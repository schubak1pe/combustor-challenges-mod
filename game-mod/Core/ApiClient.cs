using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CombustorChallenges
{
    /// <summary>Small typed client for the Combustor Challenges REST API.</summary>
    public sealed class ApiClient : IDisposable
    {
        private readonly object _gate = new object();
        private HttpClient _http;
        private string _baseUrl = "";

        public static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            DateParseHandling = DateParseHandling.None,
            Culture = System.Globalization.CultureInfo.InvariantCulture,
        };

        public string BaseUrl => _baseUrl;

        private HttpClient Client(string baseUrl)
        {
            lock (_gate)
            {
                if (_http != null && _baseUrl == baseUrl)
                {
                    return _http;
                }
                _http?.Dispose();
                _baseUrl = baseUrl;
                _http = new HttpClient
                {
                    BaseAddress = new Uri(baseUrl + "/"),
                    Timeout = TimeSpan.FromSeconds(25),
                };
                _http.DefaultRequestHeaders.UserAgent.ParseAdd("CombustorChallenges/1.0");
                return _http;
            }
        }

        public async Task<TokenResponse> RegisterAsync(
            string installId,
            string displayName,
            CancellationToken cancellationToken = default)
        {
            var body = new RegisterRequest { InstallId = installId, DisplayName = displayName };
            return await PostJsonAsync<TokenResponse>(
                "/api/v1/players/register", body, null, cancellationToken).ConfigureAwait(false);
        }

        public async Task<CampaignResponse> GetCampaignAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            return await WithRetryAsync(
                () => SendAsync<CampaignResponse>(
                    HttpMethod.Get, "/api/v1/campaign/current", null, token, null, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }

        public async Task<CatalogUploadResult> UploadCatalogAsync(
            string token,
            object catalog,
            CancellationToken cancellationToken = default)
        {
            return await PostJsonAsync<CatalogUploadResult>(
                "/api/v1/catalog", catalog, token, cancellationToken).ConfigureAwait(false);
        }

        public async Task<SubmissionResult> SubmitAsync(
            string token,
            string payloadJson,
            byte[] screenshot,
            CancellationToken cancellationToken = default)
        {
            HttpClient client = Client(ModConfig.BaseUrl);
            return await WithRetryAsync(async () =>
            {
                using var form = new MultipartFormDataContent();
                var payload = new StringContent(payloadJson, Encoding.UTF8, "application/json");
                form.Add(payload, "payload");
                if (screenshot != null && screenshot.Length > 0)
                {
                    var image = new ByteArrayContent(screenshot);
                    image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    form.Add(image, "screenshot", "engine.png");
                }
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/submissions");
                request.Content = form;
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using HttpResponseMessage response = await client
                    .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                    .ConfigureAwait(false);
                string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw BuildError(response.StatusCode, text);
                }
                return JsonConvert.DeserializeObject<SubmissionResult>(text, JsonSettings);
            }, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<T> WithRetryAsync<T>(
            Func<Task<T>> action,
            CancellationToken cancellationToken)
        {
            Exception last = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return await action().ConfigureAwait(false);
                }
                catch (ApiException ex) when (attempt < 2 && (ex.StatusCode == 0 || ex.StatusCode >= 500))
                {
                    last = ex;
                }
                catch (HttpRequestException ex) when (attempt < 2)
                {
                    last = ex;
                }
                catch (TaskCanceledException ex) when (attempt < 2 && !cancellationToken.IsCancellationRequested)
                {
                    last = ex;
                }
                await Task.Delay(400 * (attempt + 1), cancellationToken).ConfigureAwait(false);
            }
            throw last ?? new InvalidOperationException("request failed");
        }

        public async Task<JObject> HealthAsync(CancellationToken cancellationToken = default)
        {
            return await SendAsync<JObject>(
                HttpMethod.Get, "/api/v1/health", null, null, null, cancellationToken).ConfigureAwait(false);
        }

        private async Task<T> PostJsonAsync<T>(
            string path,
            object body,
            string token,
            CancellationToken cancellationToken)
        {
            string json = JsonConvert.SerializeObject(body, JsonSettings);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            return await SendAsync<T>(HttpMethod.Post, path, content, token, null, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<T> SendAsync<T>(
            HttpMethod method,
            string path,
            HttpContent content,
            string token,
            string accept,
            CancellationToken cancellationToken)
        {
            HttpClient client = Client(ModConfig.BaseUrl);
            using var request = new HttpRequestMessage(method, path);
            if (content != null)
            {
                request.Content = content;
            }
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            if (!string.IsNullOrEmpty(accept))
            {
                request.Headers.Accept.ParseAdd(accept);
            }
            using HttpResponseMessage response = await client
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);
            string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw BuildError(response.StatusCode, text);
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                return default;
            }
            return JsonConvert.DeserializeObject<T>(text, JsonSettings);
        }

        private static ApiException BuildError(HttpStatusCode code, string body)
        {
            string message = $"HTTP {(int)code}";
            try
            {
                JObject parsed = JObject.Parse(body);
                JToken detail = parsed["detail"];
                if (detail is JValue value && value.Value != null)
                {
                    message = value.Value.ToString();
                }
                else if (detail != null)
                {
                    message = detail.ToString(Formatting.None);
                }
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(body))
                {
                    message = body.Length > 400 ? body.Substring(0, 400) : body;
                }
            }
            return new ApiException((int)code, message);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _http?.Dispose();
                _http = null;
            }
        }
    }
}
