namespace InvoiceApi.Data;

// Anything that needs to know "who's asking" goes through here.
// The HTTP implementation reads from the JWT claim; tests can inject a fake.
public interface ITenantContext
{
    Guid TenantId { get; }
    string UserId { get; }
}

public class HttpTenantContext : ITenantContext
{
    public Guid TenantId { get; }
    public string UserId { get; }

    public HttpTenantContext(IHttpContextAccessor http)
    {
        var claims = http.HttpContext?.User?.Claims;
        var tenantClaim = claims?.FirstOrDefault(c => c.Type == "tenant_id")?.Value;
        var userClaim = claims?.FirstOrDefault(c => c.Type == "sub")?.Value;

        if (!Guid.TryParse(tenantClaim, out var tenantId))
            throw new UnauthorizedAccessException("tenant_id claim is missing or invalid.");

        TenantId = tenantId;
        UserId = userClaim ?? "unknown";
    }
}
