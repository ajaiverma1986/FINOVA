using FINOVA.API.Common;
using FINOVA.API.Security;
using FINOVA.DataModel.API;
using FINOVA.Provider;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace FINOVA.API.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [EnableCors("AllowAll")]
    [ResponseCache(
       Duration = -1,
       Location = ResponseCacheLocation.None,
       NoStore = true)]
    [ServiceFilter(typeof(FINOVExceptionFilterService))]
    public class DynamicIntegrationController: BaseApiController
    {
        public readonly DynamicIntegrationProvider _Provider;
        private AuthenticationHelper _callValidator = null;
        private readonly AuthenticationProvider _authenticationProvider;

        public DynamicIntegrationController()
        {
            _authenticationProvider = new AuthenticationProvider();
            _Provider = new DynamicIntegrationProvider();
            _callValidator = new AuthenticationHelper();
        }
        [HttpPost("Execute")]
        public async Task<ActionResult<ExecuteIntegrationResponse>> Execute(
        [FromBody] ExecuteIntegrationRequest request, CancellationToken ct)
        {
            if (request.Values is null || request.Values.Count > 100 || request.IntegrationCode.Length > 100)
                return BadRequest("Invalid integration request");
            // Integrate with FINOVA's existing CallerUser / AuthenticateAndAuthorize flow.
            var result = await _Provider.ExecuteAsync(request, ct);
            return Ok(result);
        }
    }
}
