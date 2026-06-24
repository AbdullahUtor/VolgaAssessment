using Microsoft.AspNetCore.Http.Features;
using VolgaAssessment.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register services
builder.Services.AddSingleton<BlobStorageService>();
builder.Services.AddSingleton<AudioNormalizer>();
builder.Services.AddSingleton<WhisperTranscriber>();

// Allow large file uploads
builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 500 * 1024 * 1024;
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthorization();
app.MapControllers();
app.Run();