using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CombustorChallenges.Rules;
using Newtonsoft.Json;

namespace CombustorChallenges
{
    public enum SubmitState
    {
        Idle,
        Uploading,
        Success,
        Failed,
    }

    /// <summary>
    /// Owns the campaign state: player identity, polling, rules and submission.
    /// All Unity calls stay on the main thread; HTTP work is async and only
    /// touches plain fields under ``_gate``.
    /// </summary>
    public sealed class CampaignService
    {
        public const string ModVersion = "1.0.0";

        private readonly ApiClient _api = new ApiClient();
        private readonly PlayerIdentity _identity = PlayerIdentity.LoadOrCreate();
        private readonly object _gate = new object();
        private readonly SemaphoreSlim _tokenGate = new SemaphoreSlim(1, 1);

        private CampaignResponse _campaign;
        private DateTimeOffset? _serverAtFetch;
        private long _fetchTimestamp;
        private string _error = "";
        private bool _busy;
        private bool _catalogUploaded;
        private bool _authorized;

        private RuleSet _rules = new RuleSet();
        private List<ObjectiveSpecModel> _objectives = new List<ObjectiveSpecModel>();

        private SubmitState _submitState = SubmitState.Idle;
        private string _submitMessage = "";
        private string _lastCatalogMessage = "";

        public bool HasChallenge
        {
            get
            {
                lock (_gate)
                {
                    return _campaign?.Active != null;
                }
            }
        }

        public ChallengeDto Active
        {
            get
            {
                lock (_gate)
                {
                    return _campaign?.Active;
                }
            }
        }

        public string Participation
        {
            get
            {
                lock (_gate)
                {
                    return _campaign?.Participation ?? "none";
                }
            }
        }

        public string Error
        {
            get
            {
                lock (_gate)
                {
                    return _error;
                }
            }
        }

        public bool Busy
        {
            get
            {
                lock (_gate)
                {
                    return _busy;
                }
            }
        }

        public string PlayerName => _identity.DisplayName;

        public string Backend => ModConfig.BaseUrl;

        public SubmitState SubmitStatus
        {
            get
            {
                lock (_gate)
                {
                    return _submitState;
                }
            }
        }

        public string SubmitMessage
        {
            get
            {
                lock (_gate)
                {
                    return _submitMessage;
                }
            }
        }

        public string CatalogMessage
        {
            get
            {
                lock (_gate)
                {
                    return _lastCatalogMessage;
                }
            }
        }

        public IReadOnlyList<AttemptDto> Attempts
        {
            get
            {
                lock (_gate)
                {
                    return _campaign?.Attempts != null
                        ? _campaign.Attempts.ToList()
                        : (IReadOnlyList<AttemptDto>)Array.Empty<AttemptDto>();
                }
            }
        }

        public double RemainingSeconds
        {
            get
            {
                DateTimeOffset? endsAt;
                DateTimeOffset? fetchedAt;
                long stamp;
                lock (_gate)
                {
                    endsAt = ParseTime(_campaign?.Active?.EndsAt);
                    fetchedAt = _serverAtFetch;
                    stamp = _fetchTimestamp;
                }
                if (!endsAt.HasValue || !fetchedAt.HasValue)
                {
                    return 0;
                }
                double elapsed = (Stopwatch.GetTimestamp() - stamp) / (double)Stopwatch.Frequency;
                return Math.Max(0, (endsAt.Value - fetchedAt.Value).TotalSeconds - elapsed);
            }
        }

        public string Countdown
        {
            get
            {
                double seconds = RemainingSeconds;
                if (seconds <= 0)
                {
                    return "0:00:00";
                }
                var span = TimeSpan.FromSeconds(seconds);
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1:00}:{2:00}",
                    (int)span.TotalHours,
                    span.Minutes,
                    span.Seconds);
            }
        }

        public double SecondsUntilNext
        {
            get
            {
                lock (_gate)
                {
                    DateTimeOffset? next = ParseTime(_campaign?.NextStartsAt);
                    DateTimeOffset? now = CurrentServerTime();
                    if (!next.HasValue || !now.HasValue)
                    {
                        return -1;
                    }
                    return Math.Max(0, (next.Value - now.Value).TotalSeconds);
                }
            }
        }

        public async Task RefreshAsync()
        {
            lock (_gate)
            {
                if (_busy)
                {
                    return;
                }
                _busy = true;
            }
            try
            {
                CampaignResponse response = await FetchAsync().ConfigureAwait(false);
                Apply(response);
            }
            catch (ApiException ex)
            {
                lock (_gate)
                {
                    _error = ex.Message;
                }
                Log.Warn("campaign refresh failed: " + ex.Message);
            }
            catch (Exception ex)
            {
                lock (_gate)
                {
                    _error = ex.Message;
                }
                Log.Warn("campaign refresh failed: " + ex.Message);
            }
            finally
            {
                lock (_gate)
                {
                    _busy = false;
                }
            }

            if (ModConfig.UploadCatalog != null && ModConfig.UploadCatalog.Value && !_catalogUploaded)
            {
                await UploadCatalogAsync().ConfigureAwait(false);
            }
        }

        public async Task<bool> UploadCatalogAsync()
        {
            try
            {
                string token = await TokenAsync().ConfigureAwait(false);
                Dictionary<string, object> catalog = CatalogBuilder.Build();
                CatalogUploadResult result = await _api
                    .UploadCatalogAsync(token, catalog)
                    .ConfigureAwait(false);
                _catalogUploaded = true;
                lock (_gate)
                {
                    _lastCatalogMessage = result.Created
                        ? "Catalog v" + result.Id + " uploaded"
                        : "Catalog unchanged (v" + result.Id + ")";
                }
                Log.Msg(_lastCatalogMessage);
                return true;
            }
            catch (Exception ex)
            {
                lock (_gate)
                {
                    _lastCatalogMessage = "Catalog upload failed: " + ex.Message;
                }
                Log.Warn("catalog upload failed: " + ex.Message);
                return false;
            }
        }

        public EvaluationResult Evaluate(EngineSnapshot snapshot)
        {
            RuleSet rules;
            List<ObjectiveSpecModel> objectives;
            lock (_gate)
            {
                rules = _rules;
                objectives = _objectives;
            }
            return RuleEngine.Evaluate(snapshot, rules, objectives);
        }

        public async Task<bool> SubmitAsync(EngineSnapshot snapshot, EvaluationResult evaluation, byte[] screenshot)
        {
            lock (_gate)
            {
                if (_submitState == SubmitState.Uploading)
                {
                    return false;
                }
                _submitState = SubmitState.Uploading;
                _submitMessage = "Uploading submission...";
            }

            try
            {
                string token = await TokenAsync().ConfigureAwait(false);
                string payload = BuildPayload(snapshot, evaluation);
                SubmissionResult result;
                try
                {
                    result = await _api.SubmitAsync(token, payload, screenshot).ConfigureAwait(false);
                }
                catch (ApiException ex) when (ex.StatusCode == 401)
                {
                    _identity.ClearToken();
                    _authorized = false;
                    token = await TokenAsync().ConfigureAwait(false);
                    result = await _api.SubmitAsync(token, payload, screenshot).ConfigureAwait(false);
                }

                lock (_gate)
                {
                    _submitState = SubmitState.Success;
                    _submitMessage = "Submission received (" + result.Status + ")";
                }
                Log.Msg("submission accepted: " + result.Id);
                await RefreshAsync().ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                lock (_gate)
                {
                    _submitState = SubmitState.Failed;
                    _submitMessage = "Upload failed: " + ex.Message;
                }
                Log.Warn("submission failed: " + ex.Message);
                return false;
            }
        }

        public void ResetSubmitState()
        {
            lock (_gate)
            {
                if (_submitState != SubmitState.Uploading)
                {
                    _submitState = SubmitState.Idle;
                    _submitMessage = "";
                }
            }
        }

        private async Task<CampaignResponse> FetchAsync()
        {
            string token = await TokenAsync().ConfigureAwait(false);
            try
            {
                return await _api.GetCampaignAsync(token).ConfigureAwait(false);
            }
            catch (ApiException ex) when (ex.StatusCode == 401)
            {
                _identity.ClearToken();
                _authorized = false;
                token = await TokenAsync().ConfigureAwait(false);
                return await _api.GetCampaignAsync(token).ConfigureAwait(false);
            }
        }

        private async Task<string> TokenAsync()
        {
            if (_authorized && !string.IsNullOrEmpty(_identity.Token))
            {
                return _identity.Token;
            }
            TokenResponse response = await _api
                .RegisterAsync(_identity.InstallId, _identity.DisplayName)
                .ConfigureAwait(false);
            _identity.Token = response.Token;
            _identity.DisplayName = string.IsNullOrEmpty(response.DisplayName)
                ? _identity.DisplayName
                : response.DisplayName;
            _identity.Save();
            _authorized = true;
            return _identity.Token;
        }

        private void Apply(CampaignResponse response)
        {
            DateTimeOffset? serverNow = ParseTime(response?.ServerTime);
            lock (_gate)
            {
                _campaign = response;
                _serverAtFetch = serverNow ?? DateTimeOffset.UtcNow;
                _fetchTimestamp = Stopwatch.GetTimestamp();
                _error = "";
                _rules = response?.Active?.Rules != null
                    ? response.Active.Rules.ToRuleSet()
                    : new RuleSet();
                _objectives = response?.Active?.Objectives != null
                    ? response.Active.Objectives.ToObjectives()
                    : new List<ObjectiveSpecModel>();
                _submitState = SubmitState.Idle;
                _submitMessage = "";
            }
        }

        private DateTimeOffset? CurrentServerTime()
        {
            if (!_serverAtFetch.HasValue)
            {
                return null;
            }
            double elapsed = (Stopwatch.GetTimestamp() - _fetchTimestamp) / (double)Stopwatch.Frequency;
            return _serverAtFetch.Value.AddSeconds(elapsed);
        }

        private string BuildPayload(EngineSnapshot snapshot, EvaluationResult evaluation)
        {
            ChallengeDto challenge = Active;
            var engine = new Dictionary<string, object>
            {
                ["grid"] = new Dictionary<string, object>
                {
                    ["width"] = snapshot.Width,
                    ["height"] = snapshot.Height,
                    ["label"] = snapshot.GridLabel,
                },
                ["components"] = snapshot.Components.Select(c => new Dictionary<string, object>
                {
                    ["kind"] = c.Kind,
                    ["material"] = c.Material,
                    ["gas"] = c.Gas,
                    ["x"] = c.X,
                    ["y"] = c.Y,
                    ["properties"] = c.Properties,
                }).ToList(),
                ["counts"] = snapshot.Counts,
                ["wall_cells"] = snapshot.WallCells,
                ["settings"] = snapshot.Settings,
            };

            var report = new Dictionary<string, object>
            {
                ["passed"] = evaluation.PassedRules,
                ["violations"] = evaluation.Violations.Select(v => new Dictionary<string, object>
                {
                    ["rule_id"] = v.RuleId,
                    ["severity"] = v.Severity,
                    ["message"] = v.Message,
                    ["component"] = v.Component == null ? null : new Dictionary<string, object>
                    {
                        ["kind"] = v.Component.Kind,
                        ["material"] = v.Component.Material,
                        ["gas"] = v.Component.Gas,
                        ["x"] = v.Component.X,
                        ["y"] = v.Component.Y,
                        ["properties"] = v.Component.Properties,
                    },
                }).ToList(),
                ["objectives"] = evaluation.Objectives.Select(o => new Dictionary<string, object>
                {
                    ["id"] = o.Id,
                    ["title"] = o.Title,
                    ["completed"] = o.Completed,
                    ["detail"] = o.Detail,
                }).ToList(),
                ["summary"] = evaluation.Summary,
                ["generated_at"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            };

            var payload = new Dictionary<string, object>
            {
                ["challenge_id"] = challenge?.Id ?? "",
                ["mod_version"] = ModVersion,
                ["game_version"] = GameInfo.GameVersion,
                ["game_hash"] = GameInfo.GameHash,
                ["submitted_at_client"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ["engine"] = engine,
                ["metrics"] = snapshot.Metrics,
                ["report"] = report,
                ["notes"] = "",
            };
            return JsonConvert.SerializeObject(payload, ApiClient.JsonSettings);
        }

        private static DateTimeOffset? ParseTime(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            if (DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out DateTimeOffset parsed))
            {
                return parsed;
            }
            return null;
        }
    }
}
