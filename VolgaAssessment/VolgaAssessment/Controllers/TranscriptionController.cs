using Microsoft.AspNetCore.Mvc;
using VolgaAssessment.Models;
using VolgaAssessment.Services;

namespace VolgaAssessment.Controllers
{
    // Controllers/TranscriptionController.cs
    [ApiController]
    [Route("api/[controller]")]
    public class TranscriptionController : ControllerBase
    {
        private readonly BlobStorageService _blob;
        private readonly WhisperTranscriber _whisper;
        private readonly AudioNormalizer _normalizer;

        public TranscriptionController(
            BlobStorageService blob,
            WhisperTranscriber whisper,
            AudioNormalizer normalizer)
        {
            _blob = blob;
            _whisper = whisper;
            _normalizer = normalizer;
        }

        // 1. Upload audio file to Blob Storage
        [HttpPost("upload")]
        [RequestSizeLimit(500 * 1024 * 1024)] // 500 MB
        public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
        {
            if (file.Length == 0)
                return BadRequest("No file provided.");

            await using var stream = file.OpenReadStream();
            var blobUrl = await _blob.UploadAudioAsync(stream, file.FileName, file.ContentType, ct);

            return Ok(new { blobUrl, message = "File uploaded. Use blobUrl to transcribe." });
        }

        // 2. Transcribe an already-uploaded blob
        [HttpPost("transcribe")]
        public async Task<IActionResult> Transcribe([FromBody] TranscribeRequest request, CancellationToken ct)
        {
            var jobId = Guid.NewGuid().ToString();

            // Download from blob
            await using var audioStream = await _blob.DownloadAudioAsync(request.BlobUrl, ct);

            // Normalize to WAV
            var fileName = Path.GetFileName(new Uri(request.BlobUrl).LocalPath);
            var format = AudioFormatDetector.Detect(fileName, audioStream);
            var wavStream = await _normalizer.ToWavAsync(audioStream, format, ct);

            // Transcribe
            var transcription = await _whisper.TranscribeAsync(wavStream, ct);

            // Build result
            var result = transcription with
            {
                JobId = jobId,
                AudioBlobUrl = request.BlobUrl,
                ProcessedAt = DateTimeOffset.UtcNow
            };

            // Save result JSON back to blob
            var resultUrl = await _blob.SaveResultAsync(jobId, result, ct);
            result = result with { ResultBlobUrl = resultUrl };

            return Ok(result);
        }

        // 3. Upload + transcribe in one shot
        [HttpPost("upload-and-transcribe")]
        [RequestSizeLimit(500 * 1024 * 1024)]
        public async Task<IActionResult> UploadAndTranscribe(IFormFile file, CancellationToken ct)
        {
            // Upload
            await using var uploadStream = file.OpenReadStream();
            var blobUrl = await _blob.UploadAudioAsync(uploadStream, file.FileName, file.ContentType, ct);

            // Transcribe
            await using var downloadStream = await _blob.DownloadAudioAsync(blobUrl, ct);
            var format = AudioFormatDetector.Detect(file.FileName, downloadStream);
            var wavStream = await _normalizer.ToWavAsync(downloadStream, format, ct);
            var transcription = await _whisper.TranscribeAsync(wavStream, ct);

            var jobId = Guid.NewGuid().ToString();
            var result = transcription with
            {
                JobId = jobId,
                AudioBlobUrl = blobUrl,
                ProcessedAt = DateTimeOffset.UtcNow
            };

            var resultUrl = await _blob.SaveResultAsync(jobId, result, ct);
            return Ok(result with { ResultBlobUrl = resultUrl });
        }

        // 4. List uploaded files
        [HttpGet("files")]
        public async Task<IActionResult> ListFiles(CancellationToken ct)
        {
            var files = await _blob.ListAudioFilesAsync(ct);
            return Ok(files);
        }
    }
}
