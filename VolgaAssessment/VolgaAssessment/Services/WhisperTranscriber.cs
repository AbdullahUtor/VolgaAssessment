using Whisper.net;
using Whisper.net.Ggml;
using VolgaAssessment.Models;

namespace VolgaAssessment.Services
{
    public class WhisperTranscriber : IAsyncDisposable
    {
        private readonly WhisperFactory _factory;
        private readonly WhisperProcessor _processor;
        private readonly ILogger<WhisperTranscriber> _logger;

        public WhisperTranscriber(
            IConfiguration config,
            ILogger<WhisperTranscriber> logger)
        {
            _logger = logger;

            var modelPath = config["Whisper:ModelPath"] ?? "models/ggml-base.bin";

            var fullModelPath = Path.IsPathRooted(modelPath)
                ? modelPath
                : Path.Combine(AppContext.BaseDirectory, modelPath);

         

            // Download model if not already present
            if (!File.Exists(fullModelPath))
            {
                _logger.LogInformation(
                    "Whisper model not found at {Path}. Downloading...", fullModelPath);

                DownloadModelAsync(fullModelPath).GetAwaiter().GetResult();

                _logger.LogInformation("Whisper model downloaded successfully.");
            }
            else
            {
                _logger.LogInformation(
                    "Whisper model found at {Path}.", fullModelPath);
            }

            // v1.9.1 factory initialization
            _factory = WhisperFactory.FromPath(fullModelPath);
            _processor = _factory.CreateBuilder()
                .WithLanguage("auto")
                .WithSegmentEventHandler(seg =>
                {
                    _logger.LogDebug(
                        "[{Start} --> {End}] {Text}",
                        seg.Start, seg.End, seg.Text);
                })
                .Build();

            _logger.LogInformation("WhisperTranscriber initialized successfully.");
        }

        private static async Task DownloadModelAsync(string modelPath)
        {
            // v1.9.1 — use WhisperGgmlDownloader.Default (static instance)
            await using var modelStream = await WhisperGgmlDownloader.Default
                .GetGgmlModelAsync(GgmlType.Base, QuantizationType.NoQuantization);

            await using var fileStream = File.Create(modelPath);
            await modelStream.CopyToAsync(fileStream);
        }

        public async Task<TranscriptionResult> TranscribeAsync(
            Stream wavStream, CancellationToken ct = default)
        {
            _logger.LogInformation("Transcription started...");

            var segments = new List<TranscriptionSegment>();

            await foreach (var seg in _processor.ProcessAsync(wavStream, ct))
            {
                if (string.IsNullOrWhiteSpace(seg.Text))
                    continue;

                segments.Add(new TranscriptionSegment
                {
                    Text = seg.Text.Trim(),
                    StartTime = seg.Start,
                    EndTime = seg.End
                });
            }

            _logger.LogInformation(
                "Transcription complete. {Count} segments found.", segments.Count);

            return new TranscriptionResult
            {
                FullText = string.Join(" ", segments.Select(s => s.Text)),
                Segments = segments,
                ProcessedAt = DateTimeOffset.UtcNow
            };
        }

        public async ValueTask DisposeAsync()
        {
            await _processor.DisposeAsync();
            _factory.Dispose();
        }
    }
}