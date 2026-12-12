using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using PropertyHub.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddJsonConsole(options => options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffK");
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<ApiExceptionFilter>();
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/sign-in";
    options.AccessDeniedPath = "/error/403";
    options.Cookie.Name = "PropertyHub.Session";
    options.SlidingExpiration = false;
});
builder.Services.AddAuthorization();

var apiAddress = builder.Configuration["PropertyHubApi:BaseUrl"] ?? "http://localhost:5081/";
builder.Services.AddHttpClient("PropertyHub", client =>
{
    client.BaseAddress = new Uri(apiAddress.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<PropertyHubClient>();
builder.Services.AddHealthChecks().AddCheck<ApiHealth>("propertyhub-api");

var app = builder.Build();
app.UseExceptionHandler("/error");
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();
