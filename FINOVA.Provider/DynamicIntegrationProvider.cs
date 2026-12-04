using FINOVA.DataModel.API;
using FINOVA.Repository;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using static FINOVA.Provider.ISecretProvider;


namespace FINOVA.Provider
{
    using System;
    using System.Linq;
    using System.Net.Http.Headers;
    using System.Security.Cryptography;
    using System.Text;
    using FINOVA.Configuration;
    using Microsoft.Extensions.Configuration;

    // ============================================================
    // DYNAMIC INTEGRATION PROVIDER
    // ============================================================

    public class DynamicIntegrationProvider
    {
        private readonly IntegrationRepository _repository;
        private readonly IHttpClientFactory _clientFactory;
        private readonly ISecretProvider _secrets;
        private readonly IConfiguration _settings;

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        public DynamicIntegrationProvider()
        {
            _repository = new IntegrationRepository();
           
        }

        // ============================================================
        // HELPER METHODS
        // ============================================================

        private static string Hash(string value)
        {
            return Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        }

        private static string? Lookup(
            Dictionary<string, string?> values,
            string key)
        {
            return values.TryGetValue(key, out var value)
                ? value
                : null;
        }

        // ============================================================
        // INTEGRATION - EXECUTE
        // ============================================================

        public async Task<ExecuteIntegrationResponse> ExecuteAsync(
            ExecuteIntegrationRequest input,
            CancellationToken ct)
        {
            // ------------------------------------------------------------
            // VALIDATE REQUEST
            // ------------------------------------------------------------

            if (input.Values is null ||
                string.IsNullOrWhiteSpace(input.IntegrationCode))
            {
                throw new ArgumentException(
                    "IntegrationCode and Values are required");
            }

            // ------------------------------------------------------------
            // GET INTEGRATION CONFIGURATION
            // ------------------------------------------------------------

            var config = await _repository.GetAsync(
                input.IntegrationCode,
                ct);

            // ------------------------------------------------------------
            // VALIDATE BASE URL AND ALLOWED HOST
            // ------------------------------------------------------------

            var baseUri = new Uri(config.BaseUrl, UriKind.Absolute);

            var allowed = FINOVAApplicationConfiguration.Instance.AllowedHosts;

            if (baseUri.Scheme != Uri.UriSchemeHttps ||!allowed.Contains(baseUri.Host,StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Integration host is not allowlisted for HTTPS.");
            }
            // ------------------------------------------------------------
            // VALIDATE ENDPOINT
            // ------------------------------------------------------------

            if (!config.Endpoint.StartsWith('/') ||
                config.Endpoint.StartsWith("//") ||
                config.Endpoint.Contains('#'))
            {
                throw new InvalidOperationException(
                    "Invalid configured endpoint");
            }

            var uri = new Uri(baseUri, config.Endpoint);

            if (uri.Host != baseUri.Host ||
                uri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    "Endpoint changed host");
            }

            // ------------------------------------------------------------
            // BUILD REQUEST PAYLOAD
            // ------------------------------------------------------------

            var requestBody = PayloadMapper.Build(
                config,
                input.Values);

            // ------------------------------------------------------------
            // INITIALIZE EXECUTION LOG
            // ------------------------------------------------------------

            var correlation = Guid.NewGuid();

            var executionId = await _repository.StartAsync(
                config.IntegrationId,
                correlation,
                input.TransactionId,
                ct);

            int? httpStatus = null;
            string? responseBody = null;
            string? externalStatus = null;
            string? error = null;

            var success = false;

            try
            {
                // ------------------------------------------------------------
                // PREPARE HTTP REQUEST
                // ------------------------------------------------------------

                var query = new List<string>();

                using var message = new HttpRequestMessage(
                    new HttpMethod(config.HttpMethod),
                    uri);

                // ------------------------------------------------------------
                // APPLY CONFIGURED PARAMETERS
                // ------------------------------------------------------------

                foreach (var p in config.Parameters)
                {
                    string? value = p.SecretName is not null
                        ? await _secrets.GetAsync(p.SecretName, ct)
                        : p.SourceKey is not null
                            ? Lookup(input.Values, p.SourceKey)
                            : p.ConstantValue;

                    if (string.IsNullOrEmpty(value) && p.Required)
                    {
                        throw new ArgumentException(
                            $"Missing parameter: {p.Name}");
                    }

                    if (value is null)
                    {
                        continue;
                    }

                    if (p.Location == "QUERY")
                    {
                        query.Add(
                            Uri.EscapeDataString(p.Name) + "=" +
                            Uri.EscapeDataString(value));
                    }
                    else if (p.Location == "HEADER")
                    {
                        if (p.Name.Equals(
                                "Authorization",
                                StringComparison.OrdinalIgnoreCase) ||
                            p.Name.Equals(
                                "Host",
                                StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "Reserved header cannot be overridden");
                        }

                        message.Headers.TryAddWithoutValidation(
                            p.Name,
                            value);
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            $"Unsupported parameter location: {p.Location}");
                    }
                }

                // ------------------------------------------------------------
                // APPLY QUERY PARAMETERS
                // ------------------------------------------------------------

                if (query.Count > 0)
                {
                    var builder = new UriBuilder(uri);
                    builder.Query = string.Join("&", query);

                    message.RequestUri = builder.Uri;
                }

                // ------------------------------------------------------------
                // CONFIGURE AUTHENTICATION
                // ------------------------------------------------------------

                if (config.AuthType == "BASIC")
                {
                    var user = await _secrets.GetAsync(
                        config.AuthUserSecretName ??
                        throw new InvalidOperationException(
                            "Username secret missing"),
                        ct);

                    var pass = await _secrets.GetAsync(
                        config.AuthPasswordSecretName ??
                        throw new InvalidOperationException(
                            "Password secret missing"),
                        ct);

                    message.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Basic",
                            Convert.ToBase64String(
                                Encoding.UTF8.GetBytes(user + ":" + pass)));
                }
                else if (config.AuthType == "BEARER")
                {
                    var token = await _secrets.GetAsync(
                        config.BearerSecretName ??
                        throw new InvalidOperationException(
                            "Token secret missing"),
                        ct);

                    message.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            token);
                }
                else if (config.AuthType != "NONE")
                {
                    throw new NotSupportedException(
                        "Unsupported auth type");
                }

                // ------------------------------------------------------------
                // CONFIGURE REQUEST CONTENT
                // ------------------------------------------------------------

                if (config.HttpMethod is "POST" or "PUT" or "PATCH")
                {
                    message.Content = new StringContent(
                        requestBody,
                        Encoding.UTF8,
                        config.RequestFormat == "JSON"
                            ? "application/json"
                            : "application/xml");
                }
                else if (config.Fields.Any(
                             f => f.Direction == "REQUEST"))
                {
                    throw new InvalidOperationException(
                        "GET/DELETE body mappings are unsupported; use query parameters");
                }

                // ------------------------------------------------------------
                // CONFIGURE REQUEST TIMEOUT
                // ------------------------------------------------------------

                using var timeout =
                    CancellationTokenSource.CreateLinkedTokenSource(ct);

                timeout.CancelAfter(
                    TimeSpan.FromSeconds(config.TimeoutSeconds));

                // ------------------------------------------------------------
                // EXECUTE HTTP REQUEST
                // ------------------------------------------------------------

                var client = _clientFactory.CreateClient(
                    "ExternalIntegration");

                using var response = await client.SendAsync(
                    message,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token);

                httpStatus = (int)response.StatusCode;

                responseBody = await response.Content.ReadAsStringAsync(
                    timeout.Token);

                // ------------------------------------------------------------
                // PARSE RESPONSE
                // ------------------------------------------------------------

                var fields = new Dictionary<string, string?>(
                    StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(responseBody))
                {
                    fields = PayloadMapper.Parse(
                        config,
                        responseBody);
                }

                // ------------------------------------------------------------
                // EXTRACT EXTERNAL STATUS
                // ------------------------------------------------------------

                var paymentStatus = Lookup(
                    fields,
                    "PaymentStatus");

                externalStatus = !string.IsNullOrWhiteSpace(paymentStatus)
                    ? paymentStatus
                    : Lookup(fields, "ExternalStatus");

                // ------------------------------------------------------------
                // MAP EXTERNAL STATUS TO FINOVA STATUS
                // ------------------------------------------------------------

                var mapped = config.Statuses.FirstOrDefault(
                    x => string.Equals(
                        x.ExternalStatus,
                        externalStatus,
                        StringComparison.OrdinalIgnoreCase));

                // ------------------------------------------------------------
                // DETERMINE HTTP SUCCESS
                // ------------------------------------------------------------

                success = response.IsSuccessStatusCode;

                if (!success)
                {
                    error = $"Partner returned HTTP {httpStatus}";
                }

                // ------------------------------------------------------------
                // RETURN INTEGRATION RESPONSE
                // ------------------------------------------------------------

                return new ExecuteIntegrationResponse(
                    correlation,
                    executionId,
                    httpStatus,
                    success,
                    externalStatus,
                    success ? mapped?.FinovaStatus : null,
                    success && (mapped?.IsFinal ?? false),
                    fields,
                    error);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // ------------------------------------------------------------
                // HANDLE CALLER CANCELLATION
                // ------------------------------------------------------------

                error = "Integration execution was cancelled";

                throw;
            }
            catch (Exception ex)
            {
                // ------------------------------------------------------------
                // HANDLE INTEGRATION EXCEPTION
                // ------------------------------------------------------------

                error = ex is HttpRequestException or TaskCanceledException
                    ? "Partner transport failure or timeout"
                    : ex.Message;

                throw;
            }
            finally
            {
                // ------------------------------------------------------------
                // UPDATE INTEGRATION EXECUTION LOG
                // ------------------------------------------------------------

                // Persist hashes and sanitized errors only.
                // Never persist credentials or raw payment data.

                await _repository.CompleteAsync(
                    executionId,
                    httpStatus,
                    success,
                    externalStatus,
                    error,
                    Hash(requestBody),
                    responseBody is null ? null : Hash(responseBody),
                    CancellationToken.None);
            }
        }
    }

}
