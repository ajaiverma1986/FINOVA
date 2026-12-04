using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FINOVA.DataModel.API
{
    public sealed record ExecuteIntegrationRequest(string IntegrationCode, long? TransactionId, Dictionary<string, string?> Values);
    public sealed record ExecuteIntegrationResponse(Guid CorrelationId, long ExecutionId, int? HttpStatus,
        bool HttpSuccess, string? ExternalStatus, int? FinovaStatus, bool IsFinal,
        Dictionary<string, string?> Fields, string? Error);
    public sealed class IntegrationDefinition
    {
        public int IntegrationId { get; set; }
        public string IntegrationCode { get; set; } = "";
        public string BaseUrl { get; set; } = "";
        public string Endpoint { get; set; } = "";
        public string HttpMethod { get; set; } = "POST";
        public string RequestFormat { get; set; } = "JSON";
        public string ResponseFormat { get; set; } = "JSON";
        public string AuthType { get; set; } = "NONE";
        public string? AuthUserSecretName { get; set; }
        public string? AuthPasswordSecretName { get; set; }
        public string? BearerSecretName { get; set; }
        public string? RequestRoot { get; set; }
        public int TimeoutSeconds { get; set; } = 30;
        public List<IntegrationParameter> Parameters { get; } = new();
        public List<IntegrationField> Fields { get; } = new();
        public List<IntegrationStatus> Statuses { get; } = new();
    }
    public sealed record IntegrationParameter(string Location, string Name, string? SourceKey,
        string? ConstantValue, string? SecretName, bool Required);
    public sealed record IntegrationField(string Direction, string SourceKey, string TargetPath, bool Required);
    public sealed record IntegrationStatus(string ExternalStatus, int? FinovaStatus, bool IsFinal);
}
