using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FINOVA.Provider
{
    public interface ISecretProvider
    {
        Task<string> GetAsync(string secretName, CancellationToken ct);
        public sealed class EnvironmentSecretProvider : ISecretProvider
        {
            public Task<string> GetAsync(string secretName, CancellationToken ct)
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(secretName, "^[A-Za-z0-9_]+$"))
                    throw new InvalidOperationException("Invalid secret reference");
                var secret = Environment.GetEnvironmentVariable("FINOVA_SECRET_" + secretName);
                return Task.FromResult(secret ?? throw new InvalidOperationException("Required secret is unavailable"));
            }
        }
    }
}
