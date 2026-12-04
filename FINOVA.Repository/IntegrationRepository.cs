using FINOVA.DataModel.API;
using FINOVA.Repository.Shared;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FINOVA.Database;

namespace FINOVA.Repository
{
    public class IntegrationRepository : BaseRepository
    {
        public readonly IFINOVADatabase _database = null;

        public IntegrationRepository()
        {
            _database = new FINOVADatabase();
        }
        public async Task<IntegrationDefinition> GetAsync(string code, CancellationToken ct)
        {
            IntegrationDefinition response = new IntegrationDefinition();

            var dbCommand =
                _database.GetStoredProcCommand("[API].[usp_GetIntegrationConfiguration]");

            _database.AddInParameter(dbCommand, "@IntegrationCode", code);

            using (var reader = await _database.ExecuteReaderAsync(dbCommand))
            {
                if (!await reader.ReadAsync(ct))
                {
                    throw new InvalidOperationException("Integration not found");
                }

                response.IntegrationId = Convert.ToInt32(reader["IntegrationId"]);
                response.IntegrationCode = GetStringValue(reader, "IntegrationCode")!;
                response.BaseUrl = GetStringValue(reader, "BaseUrl")!;
                response.Endpoint = GetStringValue(reader, "Endpoint")!;
                response.HttpMethod = GetStringValue(reader, "HttpMethod")!;
                response.RequestFormat = GetStringValue(reader, "RequestFormat")!;
                response.ResponseFormat = GetStringValue(reader, "ResponseFormat")!;
                response.AuthType = GetStringValue(reader, "AuthType")!;
                response.AuthUserSecretName = GetStringValue(reader, "AuthUserSecretName");
                response.AuthPasswordSecretName = GetStringValue(reader, "AuthPasswordSecretName");
                response.BearerSecretName = GetStringValue(reader, "BearerSecretName");
                response.RequestRoot = GetStringValue(reader, "RequestRoot");
                response.TimeoutSeconds = Convert.ToInt32(reader["TimeoutSeconds"]);

                // Second Result Set - Parameters
                if (await reader.NextResultAsync(ct))
                {
                    while (await reader.ReadAsync(ct))
                    {
                        response.Parameters.Add(new(
                            GetStringValue(reader, "ParameterLocation")!,
                            GetStringValue(reader, "ParameterName")!,
                            GetStringValue(reader, "SourceKey"),
                            GetStringValue(reader, "ConstantValue"),
                            GetStringValue(reader, "SecretName"),
                            Convert.ToBoolean(reader["IsRequired"])));
                    }
                }

                // Third Result Set - Fields
                if (await reader.NextResultAsync(ct))
                {
                    while (await reader.ReadAsync(ct))
                    {
                        response.Fields.Add(new(
                            GetStringValue(reader, "Direction")!,
                            GetStringValue(reader, "SourceKey")!,
                            GetStringValue(reader, "TargetPath")!,
                            Convert.ToBoolean(reader["IsRequired"])));
                    }
                }

                // Fourth Result Set - Statuses
                if (await reader.NextResultAsync(ct))
                {
                    while (await reader.ReadAsync(ct))
                    {
                        response.Statuses.Add(new(
                            GetStringValue(reader, "ExternalStatus")!,
                            reader["FinovaStatus"] is DBNull
                                ? null
                                : Convert.ToInt32(reader["FinovaStatus"]),
                            Convert.ToBoolean(reader["IsFinal"])));
                    }
                }
            }

            return response;
        }
        public async Task<long> StartAsync(int integrationId, Guid correlationId, long? transactionId, CancellationToken ct)
        {
            var dbCommand =
                _database.GetStoredProcCommand("[API].[usp_LogIntegrationStart]");

            _database.AddInParameter(
                dbCommand,
                "@IntegrationId",
                integrationId);

            _database.AddInParameter(
                dbCommand,
                "@CorrelationId",
                correlationId);

            _database.AddInParameter(
                dbCommand,
                "@TransactionId",
                (object?)transactionId ?? DBNull.Value);

            _database.AddOutParameter(
                dbCommand,
                "@ExecutionId",
                DbType.Int64,
                8);

            await _database.ExecuteNonQueryAsync(dbCommand);

            return Convert.ToInt64(
                _database.GetParameterValue(dbCommand, "@ExecutionId"));
        }
        public async Task CompleteAsync(long id, int? httpStatus, bool success, string? externalStatus, string? error, string? requestHash, string? responseHash, CancellationToken ct)
        {
            var dbCommand =
                _database.GetStoredProcCommand("[API].[usp_LogIntegrationComplete]");

            _database.AddInParameter(
                dbCommand,
                "@ExecutionId",
                id);

            _database.AddInParameter(
                dbCommand,
                "@HttpStatus",
                (object?)httpStatus ?? DBNull.Value);

            _database.AddInParameter(
                dbCommand,
                "@IsSuccess",
                success);

            _database.AddInParameter(
                dbCommand,
                "@ExternalStatus",
                (object?)externalStatus ?? DBNull.Value);

            _database.AddInParameter(
                dbCommand,
                "@ErrorMessage",
                (object?)error ?? DBNull.Value);

            _database.AddInParameter(
                dbCommand,
                "@RequestHash",
                (object?)requestHash ?? DBNull.Value);

            _database.AddInParameter(
                dbCommand,
                "@ResponseHash",
                (object?)responseHash ?? DBNull.Value);

            await _database.ExecuteNonQueryAsync(dbCommand);
        }
    }
}
