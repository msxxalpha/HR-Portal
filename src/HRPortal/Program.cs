using HRPortal.Data;
using HRPortal.Middleware;
using HRPortal.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Professional;

var builder = WebApplication.CreateBuilder(args);

var dataProtectionKeyPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys");
Directory.CreateDirectory(dataProtectionKeyPath);

builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyPath))
    .SetApplicationName("HRPortal");

builder.Services.AddControllersWithViews(options =>
{
    // Settings are intentionally optional for the first release.
    // Required validation is applied explicitly by forms that need it (for example Employees).
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
    o.IdleTimeout = TimeSpan.FromHours(4);
});

var configuredConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(configuredConnectionString))
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is not configured. Set it in appsettings or as the ConnectionStrings__DefaultConnection environment variable.");

var sqlConnection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(configuredConnectionString);

if (string.Equals(
        sqlConnection.Password,
        "SET_IN_IIS",
        StringComparison.Ordinal))
{
    throw new InvalidOperationException(
        "The SQL Server password is not configured. Set ConnectionStrings__DefaultConnection on the server/IIS Application Pool.");
}

// This application is deployed with SQL Server credentials. If credentials are
// supplied, explicitly disable Windows/Integrated Authentication so an IIS
// Application Pool identity cannot silently replace the configured SQL login.
if (!string.IsNullOrWhiteSpace(sqlConnection.UserID) &&
    !string.IsNullOrWhiteSpace(sqlConnection.Password))
{
    sqlConnection.IntegratedSecurity = false;
}

builder.Services.AddDbContext<HRPortalDbContext>(o =>
    o.UseSqlServer(sqlConnection.ConnectionString));

builder.Services.AddScoped<SystemSettingsService>();
builder.Services.AddScoped<EnvironmentSettingsService>();
builder.Services.AddSingleton<AuditLogQueue>();
builder.Services.AddHostedService<AuditLogWriter>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<OtpService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<ReportCredentialProtector>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<InputQueryService>();
builder.Services.AddScoped<PersonnelOrderReportService>();
builder.Services.AddSingleton<TemporaryReportImageStore>();
builder.Services.AddHostedService<TemporaryReportImageCleanupService>();
builder.Services.AddSingleton<EngineeringDocumentFileStore>();
builder.Services.AddSingleton<EngineeringDocumentImageStore>();
builder.Services.AddHostedService<EngineeringDocumentImageCleanupService>();
builder.Services.AddScoped<AnnouncementService>();
builder.Services.AddScoped<EmployeeExcelService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddScoped<IClaimsTransformation, PermissionClaimsTransformation>();
builder.Services.AddScoped<WorkflowService>();
builder.Services.AddScoped<WorkflowFormSubmissionService>();
// Discover code-first workflow form providers automatically. A future custom form
// only needs to implement IWorkflowFormDefinitionProvider; no per-form DI wiring.
foreach (var providerType in typeof(IWorkflowFormDefinitionProvider).Assembly.GetTypes()
    .Where(type => !type.IsAbstract && !type.IsInterface &&
        typeof(IWorkflowFormDefinitionProvider).IsAssignableFrom(type)))
{
    builder.Services.AddSingleton(typeof(IWorkflowFormDefinitionProvider), providerType);
}
builder.Services.AddScoped<SystemFormRegistrationService>();
builder.Services.AddScoped<MonthlyPerformanceService>();
builder.Services.AddScoped<OrganizationalAttitudeSamplingService>();
builder.Services.AddScoped<OrganizationalAttitudePeriodPurgeService>();
builder.Services.AddScoped<MonthlyPerformanceImprovementService>();
builder.Services.AddScoped<ContractRenewalWorkflowService>();
builder.Services.AddHostedService<ContractRenewalEvaluationTimeoutService>();
builder.Services.AddHostedService<OrganizationalAttitudePeriodClosureService>();
builder.Services.AddScoped<ContractRenewalPdfService>();
builder.Services.AddScoped<WorkflowProcessPdfService>();
builder.Services.AddScoped<EmploymentContractPdfService>();
builder.Services.AddScoped<ISmsService, ConfigurableSmsService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Denied";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireClaim("IsAdmin", "1"));

    foreach (var permission in RoleService.DefaultPermissions.Where(x => x.Code != "Workflow.Inbox"))
        options.AddPolicy(permission.Code, policy =>
            policy.RequireAssertion(context =>
                PermissionAuthorization.HasPermission(context.User, permission.Code)));

    options.AddPolicy("Workflow.Inbox", policy =>
        policy.RequireAssertion(context =>
            // Every authenticated employee may open the inbox and their own request
            // list. Actual task visibility and actions remain scoped by current
            // organizational-node ownership inside WorkflowService.
            context.User.HasClaim("IsAdmin", "1") ||
            (context.User.HasClaim("UserType", "Employee") &&
             context.User.HasClaim(c => c.Type == "EmployeeId" && !string.IsNullOrWhiteSpace(c.Value))) ||
            PermissionAuthorization.HasPermission(context.User, "Workflow.Inbox") ||
            PermissionAuthorization.HasPermission(context.User, "Workflow.SkipStep") ||
            context.User.HasClaim("Permission", "ContractRenewal.Manage")));

    options.AddPolicy("MonthlyPerformance.ReadEvaluation", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim("IsAdmin", "1") ||
            context.User.HasClaim("Permission", "MonthlyPerformance.View") ||
            context.User.HasClaim("Permission", "MonthlyPerformance.Evaluate")));

    options.AddPolicy("UsersRoles.Manage", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim("IsAdmin", "1") ||
            context.User.HasClaim("Permission", "Users.Manage") ||
            context.User.HasClaim("Permission", "Roles.Manage")));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HRPortalDbContext>();
    await DatabaseInitializer.InitializeAsync(db);
    var formRegistration = scope.ServiceProvider.GetRequiredService<SystemFormRegistrationService>();
    await formRegistration.SyncAsync();

    // Repair active contract-renewal runtime routes created before the
    // supervisor-rank entry rule was corrected. The operation is idempotent
    // and writes an explicit workflow-history/audit event for every repair.
    var workflowService = scope.ServiceProvider.GetRequiredService<WorkflowService>();
    var repairedRenewalRoutes = await workflowService.RepairInFlightContractRenewalEvaluationRoutesAsync();
    if (repairedRenewalRoutes > 0)
        app.Logger.LogInformation("Repaired {Count} active contract-renewal evaluation routes to start at the first supervisor position.", repairedRenewalRoutes);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseSession();
app.UseAuthentication();

// Capture the full request pipeline, including authorization failures and
// maintenance redirects, while the authenticated principal is already available.
app.UseMiddleware<ActivityAuditMiddleware>();

// Maintenance enforcement runs after cookie authentication so a signed-in
// system administrator can continue working while employee access is paused.
app.UseMiddleware<MaintenanceModeMiddleware>();
app.Use(async (ctx, next) =>
{
    // First-login national ID credentials are temporary. Only password change and logout
    // are accessible until a personal password is set.
    if (ctx.User.Identity?.IsAuthenticated == true &&
        ctx.User.HasClaim("MustChangeInitialPassword", "1") &&
        !ctx.Request.Path.StartsWithSegments("/Account/PersonalPassword") &&
        !ctx.Request.Path.StartsWithSegments("/Account/Logout"))
    {
        ctx.Response.Redirect("/Account/PersonalPassword");
        return;
    }
    await next();
});
app.UseAuthorization();

app.MapControllerRoute(
    name: "root",
    pattern: "",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "employees",
    pattern: "Employees/{action=Index}/{id?}",
    defaults: new { controller = "Employees" });

app.MapControllerRoute(
    name: "organization",
    pattern: "Organization/{action=Index}/{id?}",
    defaults: new { controller = "Organization" });

app.MapControllerRoute(
    name: "personnel-order",
    pattern: "PersonnelOrder/{action=Index}/{id?}",
    defaults: new { controller = "PersonnelOrder" });

app.MapControllerRoute(
    name: "workflow",
    pattern: "Workflow/{action=Inbox}/{id?}",
    defaults: new { controller = "Workflow" });

app.MapControllerRoute(
    name: "announcements",
    pattern: "Announcements/{action=Index}/{id?}",
    defaults: new { controller = "Announcements" });

app.MapControllerRoute(
    name: "input-queries",
    pattern: "InputQueries/{action=Index}/{id?}",
    defaults: new { controller = "InputQueries" });

app.MapControllerRoute(
    name: "payroll",
    pattern: "Payroll/{action=Payslip}/{id?}",
    defaults: new { controller = "Payroll" });

app.MapControllerRoute(
    name: "support",
    pattern: "Support/{action=Index}/{id?}",
    defaults: new { controller = "Support" });

app.MapControllerRoute(
    name: "settings",
    pattern: "SystemSettings/{action=Index}/{id?}",
    defaults: new { controller = "SystemSettings" });

app.MapControllerRoute(
    name: "account",
    pattern: "Account/{action=Login}/{id?}",
    defaults: new { controller = "Account" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();