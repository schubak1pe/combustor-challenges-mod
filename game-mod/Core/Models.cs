using System;
using System.Collections.Generic;
using System.Linq;
using CombustorChallenges.Rules;
using Newtonsoft.Json;

namespace CombustorChallenges
{
    public sealed class TokenResponse
    {
        [JsonProperty("token")] public string Token = "";
        [JsonProperty("role")] public string Role = "";
        [JsonProperty("display_name")] public string DisplayName = "";
        [JsonProperty("server_time")] public string ServerTime = "";
        [JsonProperty("expires_in")] public long ExpiresIn;
    }

    public sealed class RegisterRequest
    {
        [JsonProperty("install_id")] public string InstallId = "";
        [JsonProperty("display_name")] public string DisplayName = "";
    }

    public sealed class AttemptDto
    {
        [JsonProperty("id")] public long Id;
        [JsonProperty("challenge_id")] public string ChallengeId = "";
        [JsonProperty("status")] public string Status = "";
        [JsonProperty("ordinal")] public int Ordinal;
        [JsonProperty("submission_id")] public string SubmissionId;
        [JsonProperty("submission_status")] public string SubmissionStatus;
    }

    public sealed class ObjectiveDto
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("title")] public string Title = "";
        [JsonProperty("description")] public string Description = "";
        [JsonProperty("metric")] public string Metric;
        [JsonProperty("target")] public double? Target;
    }

    public sealed class LimitsDto
    {
        [JsonProperty("max_injectors")] public int? MaxInjectors;
        [JsonProperty("max_injector_rate")] public double? MaxInjectorRate;
        [JsonProperty("max_total_injector_rate")] public double? MaxTotalInjectorRate;
        [JsonProperty("max_wall_cells")] public int? MaxWallCells;
        [JsonProperty("min_thrust")] public double? MinThrust;
        [JsonProperty("max_thrust")] public double? MaxThrust;
        [JsonProperty("min_efficiency")] public double? MinEfficiency;
    }

    public sealed class RequiredComponentDto
    {
        [JsonProperty("kind")] public string Kind = "";
        [JsonProperty("min_count")] public int MinCount = 1;
        [JsonProperty("max_count")] public int? MaxCount;
    }

    public sealed class RulesDto
    {
        [JsonProperty("allowed_tools")] public List<string> AllowedTools = new List<string>();
        [JsonProperty("forbidden_tools")] public List<string> ForbiddenTools = new List<string>();
        [JsonProperty("allowed_materials")] public List<string> AllowedMaterials = new List<string>();
        [JsonProperty("forbidden_materials")] public List<string> ForbiddenMaterials = new List<string>();
        [JsonProperty("allowed_gases")] public List<string> AllowedGases = new List<string>();
        [JsonProperty("forbidden_gases")] public List<string> ForbiddenGases = new List<string>();
        [JsonProperty("required_components")] public List<RequiredComponentDto> Required = new List<RequiredComponentDto>();
        [JsonProperty("limits")] public LimitsDto Limits = new LimitsDto();
    }

    public sealed class ChallengeDto
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("title")] public string Title = "";
        [JsonProperty("description")] public string Description = "";
        [JsonProperty("instructions")] public string Instructions = "";
        [JsonProperty("difficulty")] public string Difficulty = "normal";
        [JsonProperty("status")] public string Status = "";
        [JsonProperty("starts_at")] public string StartsAt;
        [JsonProperty("ends_at")] public string EndsAt;
        [JsonProperty("image_url")] public string ImageUrl;
        [JsonProperty("rules")] public RulesDto Rules = new RulesDto();
        [JsonProperty("objectives")] public List<ObjectiveDto> Objectives = new List<ObjectiveDto>();
    }

    public sealed class CampaignResponse
    {
        [JsonProperty("server_time")] public string ServerTime;
        [JsonProperty("active")] public ChallengeDto Active;
        [JsonProperty("next_starts_at")] public string NextStartsAt;
        [JsonProperty("attempts")] public List<AttemptDto> Attempts = new List<AttemptDto>();
        [JsonProperty("participation")] public string Participation = "none";
    }

    public sealed class SubmissionResult
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("status")] public string Status = "";
        [JsonProperty("submitted_at")] public string SubmittedAt;
    }

    public sealed class CatalogUploadResult
    {
        [JsonProperty("created")] public bool Created;
        [JsonProperty("id")] public long Id;
        [JsonProperty("content_hash")] public string ContentHash = "";
        [JsonProperty("summary")] public Newtonsoft.Json.Linq.JObject Summary;
    }

    public sealed class ApiException : Exception
    {
        public int StatusCode { get; }

        public ApiException(int statusCode, string message) : base(message)
        {
            StatusCode = statusCode;
        }
    }

    public static class DtoMapper
    {
        public static RuleSet ToRuleSet(this RulesDto dto)
        {
            var rules = new RuleSet();
            if (dto == null)
            {
                return rules;
            }
            Add(rules.AllowedTools, dto.AllowedTools);
            Add(rules.ForbiddenTools, dto.ForbiddenTools);
            Add(rules.AllowedMaterials, dto.AllowedMaterials);
            Add(rules.ForbiddenMaterials, dto.ForbiddenMaterials);
            Add(rules.AllowedGases, dto.AllowedGases);
            Add(rules.ForbiddenGases, dto.ForbiddenGases);
            if (dto.Required != null)
            {
                foreach (var item in dto.Required)
                {
                    if (!string.IsNullOrEmpty(item.Kind))
                    {
                        rules.Required.Add(new RequiredComponentRule
                        {
                            Kind = item.Kind,
                            MinCount = item.MinCount,
                            MaxCount = item.MaxCount,
                        });
                    }
                }
            }
            var limits = dto.Limits ?? new LimitsDto();
            rules.Limits = new NumericLimits
            {
                MaxInjectors = limits.MaxInjectors,
                MaxInjectorRate = limits.MaxInjectorRate,
                MaxTotalInjectorRate = limits.MaxTotalInjectorRate,
                MaxWallCells = limits.MaxWallCells,
                MinThrust = limits.MinThrust,
                MaxThrust = limits.MaxThrust,
                MinEfficiency = limits.MinEfficiency,
            };
            return rules;
        }

        public static List<ObjectiveSpecModel> ToObjectives(this IEnumerable<ObjectiveDto> source)
        {
            var list = new List<ObjectiveSpecModel>();
            if (source == null)
            {
                return list;
            }
            foreach (var item in source)
            {
                list.Add(new ObjectiveSpecModel
                {
                    Id = item.Id,
                    Title = item.Title,
                    Description = item.Description,
                    Metric = item.Metric,
                    Target = item.Target,
                });
            }
            return list;
        }

        private static void Add(List<string> target, IEnumerable<string> source)
        {
            if (source == null)
            {
                return;
            }
            foreach (string item in source)
            {
                if (!string.IsNullOrWhiteSpace(item) && !target.Contains(item, StringComparer.OrdinalIgnoreCase))
                {
                    target.Add(item.Trim());
                }
            }
        }
    }
}
