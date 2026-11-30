namespace StudentSyncApi;

public sealed class StudentAuthorizationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, AuthTokenService auth)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/students") || path.StartsWithSegments("/sync"))
        {
            if (!context.Request.IsHttps) { context.Response.StatusCode = 426; return; }
            var profile = auth.Validate(AuthTokenService.GetBearer(context.Request));
            if (profile is null) { context.Response.StatusCode = 401; return; }
            if ((context.Request.Method != "GET" || path.StartsWithSegments("/sync"))
                && profile.Role != "Administrator")
            { context.Response.StatusCode = 403; return; }
        }
        await next(context);
    }
}
