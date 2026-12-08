using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.Config;
using PalermoAgenda.Application.Profiles;
using PalermoAgenda.Application.Services.Implementations;
using PalermoAgenda.Application.Services.Interfaces;
using PalermoAgenda.Infraestructure.Data;
using PalermoAgenda.Infraestructure.Repository.Implementations;
using PalermoAgenda.Infraestructure.Repository.Interfaces;
using PalermosTattooAgenda0.Web.Middleware;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Services;
using PalermosTattooAgenda0.Web.Validations;
using Serilog;
using Serilog.Events;
using System.Globalization;
using System.Text;
using Hangfire;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Mensajes de validación (atributos sin mensaje, requerido implícito y conversión de datos)
// Internacionalización: los textos se leen de los archivos .resx (carpeta Resources)
builder.Services.AddLocalization();
builder.Services.AddControllersWithViews(options =>
{
    // Tras cerrar sesión, el botón "Atrás" no debe mostrar páginas privadas guardadas en caché
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
})
    // Etiquetas [Display] y mensajes de validación de los DTO según el idioma activo
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (tipo, factory) => factory.Create(typeof(TextosValidacion)));
builder.Services.AddOptions<MvcOptions>()
    .Configure<IStringLocalizer<TextosValidacion>>((options, textos) => MensajesValidacionEspanolProvider.Configurar(options, textos));
// Validación en el navegador del atributo CustomDateValidation
builder.Services.AddSingleton<IValidationAttributeAdapterProvider, CustomValidationAttributeAdapterProvider>();
//***********************
// Configurar D.I.
//Repository
builder.Services.AddTransient<IRepositoryArtista, RepositoryArtista>();
builder.Services.AddTransient<IRepositoryProducto, RepositoryProducto>();
builder.Services.AddTransient<IRepositoryFactura, RepositoryFactura>();
builder.Services.AddTransient<IRepositoryCita, RepositoryCita>();
builder.Services.AddTransient<IRepositoryServicio, RepositoryServicio>();
builder.Services.AddTransient<IRepositoryHorario, RepositoryHorario>();
builder.Services.AddTransient<IRepositoryBloqueo, RepositoryBloqueo>();
builder.Services.AddTransient<IRepositoryUsuario, RepositoryUsuario>();
builder.Services.AddTransient<IRepositoryCategoria, RepositoryCategoria>();
builder.Services.AddTransient<IRepositoryReporte, RepositoryReporte>();


//Services
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IServiceInstagram, ServiceInstagram>();
builder.Services.AddTransient<IServiceArtista, ServiceArtista>();
builder.Services.AddTransient<IServiceProducto, ServiceProducto>();
builder.Services.AddTransient<IServiceCita, ServiceCita>();
builder.Services.AddTransient<IServiceFactura, ServiceFactura>();
builder.Services.AddTransient<IServiceServicio, ServiceServicio>();
builder.Services.AddTransient<IServiceHorario, ServiceHorario>();
builder.Services.AddTransient<IServiceBloqueo, ServiceBloqueo>();
builder.Services.AddTransient<IServiceUsuario, ServiceUsuario>();
builder.Services.AddTransient<IServiceCategoria, ServiceCategoria>();
builder.Services.AddTransient <IServiceCorreo, ServiceCorreo> ();
builder.Services.AddTransient<IServiceRecordatorio, ServiceRecordatorio>();
builder.Services.AddTransient<IServiceTokenCita, ServiceTokenCita>();
builder.Services.AddTransient<IServiceReporte, ServiceReporte>();
//Configurar Automapper
builder.Services.AddAutoMapper(config =>
{
    config.AddProfile<HorarioProfile>();
    config.AddProfile<BloqueoProfile>();
    config.AddProfile<ArtistaProfile>();
    config.AddProfile<CategoriaProfile>();
    config.AddProfile<ProductoProfile>();
    config.AddProfile<FacturaDetalleProfile>();
    config.AddProfile<FacturaProfile>();
    config.AddProfile<RolProfile>();
    config.AddProfile<UsuarioProfile>();
    config.AddProfile<ServicioProfile>();
    config.AddProfile<EstadoCitaProfile>();
    config.AddProfile<CitaProfile>();
   

});
// Mapeo de la clase AppConfig para leer appsettings.json (SMTP)
builder.Services.Configure<AppConfig>(builder.Configuration);

// Configuar Conexión a la Base de Datos SQL
builder.Services.AddDbContext<PalermosTattooContext>(options =>
{
    // it read appsettings.json file

    options.UseSqlServer(builder.Configuration.GetConnectionString("SqlServerDataBase"));
    if (builder.Environment.IsDevelopment())
        options.EnableSensitiveDataLogging();
});
// Hangfire: guarda las tareas en la misma base de datos (esquema HangFire)
builder.Services.AddHangfire(config => config
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("SqlServerDataBase"))
    // Si la tarea falla, se reintenta hasta 3 veces
    .UseFilter(new AutomaticRetryAttribute { Attempts = 3 }));
// Servidor que ejecuta las tareas
builder.Services.AddHangfireServer();

//***********************
//Configuración Serilog
// Logger. P.E. Verbose = muestra SQl Statement
var logger = new LoggerConfiguration()
                    // Limitar la información de depuración
                    .MinimumLevel.Override("Microsoft", LogEventLevel.Error)
                    .Enrich.FromLogContext()
                    // Log LogEventLevel.Verbose muestra mucha información, pero no es necesaria solo para el proceso de depuración
                    .WriteTo.Console(LogEventLevel.Information)
                    .WriteTo.Logger(l => l.Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Information).WriteTo.File(@"Logs\Info-.log", shared: true, encoding: Encoding.ASCII, rollingInterval: RollingInterval.Day))
                    .WriteTo.Logger(l => l.Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Debug).WriteTo.File(@"Logs\Debug-.log", shared: true, encoding: System.Text.Encoding.ASCII, rollingInterval: RollingInterval.Day))
                    .WriteTo.Logger(l => l.Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Warning).WriteTo.File(@"Logs\Warning-.log", shared: true, encoding: System.Text.Encoding.ASCII, rollingInterval: RollingInterval.Day))
                    .WriteTo.Logger(l => l.Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Error).WriteTo.File(@"Logs\Error-.log", shared: true, encoding: Encoding.ASCII, rollingInterval: RollingInterval.Day))
                    .WriteTo.Logger(l => l.Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Fatal).WriteTo.File(@"Logs\Fatal-.log", shared: true, encoding: Encoding.ASCII, rollingInterval: RollingInterval.Day))
                    .CreateLogger();

builder.Host.UseSerilog(logger);
//***************************
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login/Index";          // sin sesión → aquí
        options.AccessDeniedPath = "/Login/Forbidden"; // con sesión pero sin el rol → aquí
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        options.SlidingExpiration = true;
    });

// QuestPDF (comprobante de factura): licencia Community, gratuita para este uso
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Llaves de Data Protection en una carpeta del sitio: en el hosting el proceso se reinicia
// seguido y, sin esto, se pierden las sesiones y dejan de servir los enlaces de confirmar cita
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "Keys")))
    .SetApplicationName("PalermosTattoo");

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    // Error control Middleware
    app.UseMiddleware<ErrorHandlingMiddleware>();
}


//Activar soporte a la solicitud de registro con SERILOG
app.UseSerilogRequestLogging();

app.UseHttpsRedirection();
app.UseStaticFiles();



var cultura = new CultureInfo("es-CR");
cultura.NumberFormat.NumberDecimalSeparator = ".";
cultura.NumberFormat.NumberGroupSeparator = ",";
var culturas = new[] { cultura, new CultureInfo("en-US") };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    // Formatos de fecha y número
    SupportedCultures = culturas,
    // Archivos .resx que se usan
    SupportedUICultures = culturas,
    // El idioma depende solo de la cookie; sin cookie se usa español
    RequestCultureProviders = new List<IRequestCultureProvider> { new CookieRequestCultureProvider() }
});

app.UseRouting();
app.UseAuthentication();   
app.UseAuthorization();

// Activar Antiforgery 
app.UseAntiforgery();

// Panel de Hangfire (por defecto solo se abre desde la misma computadora)
app.UseHangfireDashboard("/hangfire");

// Tarea programada: todos los días a las 12:00 m. d., hora de Costa Rica
// (explícita: el servidor del hosting puede estar en otra zona horaria)
TimeZoneInfo zonaCostaRica;
try { zonaCostaRica = TimeZoneInfo.FindSystemTimeZoneById("Central America Standard Time"); }
catch (TimeZoneNotFoundException) { zonaCostaRica = TimeZoneInfo.FindSystemTimeZoneById("America/Costa_Rica"); }
app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<IServiceRecordatorio>(
        "recordatorio-citas",
        servicio => servicio.EnviarRecordatoriosAsync(),
        "0 12 * * *",
        new RecurringJobOptions { TimeZone = zonaCostaRica });
// Para revisar en el log del hosting en qué zona horaria corre el servidor
app.Logger.LogInformation("Zona horaria del servidor: {Zona} (UTC{Desfase}); hora local {Hora}",
    TimeZoneInfo.Local.Id, TimeZoneInfo.Local.BaseUtcOffset, DateTime.Now);

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();  