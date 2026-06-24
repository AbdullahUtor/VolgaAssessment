using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Blobs.Specialized;
using System.Text.Json;
using VolgaAssessment.Models;

namespace VolgaAssessment.Services
{
    public class BlobStorageService
    {
        private readonly BlobServiceClient _client;
        private readonly string _audioContainer;
        private readonly string _resultsContainer;
        private readonly ILogger<BlobStorageService> _logger;

        public BlobStorageService(
            IConfiguration config,
            ILogger<BlobStorageService> logger)
        {
            _logger = logger;

            var connectionString = config["AzureBlobStorage:ConnectionString"]
                ?? throw new InvalidOperationException(
                    "AzureBlobStorage:ConnectionString is not configured.");

            _audioContainer = config["AzureBlobStorage:AudioContainer"]
                ?? "audio-uploads";

            _resultsContainer = config["AzureBlobStorage:ResultsContainer"]
                ?? "transcription-results";

            // v12.29.1 — instantiate directly with connection string
            _client = new BlobServiceClient(connectionString);

            _logger.LogInformation("BlobStorageService initialized.");
        }

        // Upload audio file → returns blob URL
        public async Task<string> UploadAudioAsync(
            Stream fileStream,
            string fileName,
            string contentType,
            CancellationToken ct = default)
        {
            // v12.29.1 — GetBlobContainerClient (not GetContainerClient)
            var container = _client.GetBlobContainerClient(_audioContainer);
            await container.CreateIfNotExistsAsync(
                PublicAccessType.None, cancellationToken: ct);

            var blobName = $"{Guid.NewGuid()}/{fileName}";
            var blob = container.GetBlobClient(blobName);

            await blob.UploadAsync(
                fileStream,
                new BlobHttpHeaders { ContentType = contentType },
                cancellationToken: ct);

            _logger.LogInformation("Uploaded audio blob: {BlobName}", blobName);

            return blob.Uri.ToString();
        }

        // Download audio from blob → returns stream

        public async Task<Stream> DownloadAudioAsync(string blobUrl, CancellationToken ct = default)
        {
            var uri = new Uri(blobUrl);
            var segments = uri.AbsolutePath.TrimStart('/').Split('/', 2);
            var containerName = segments[0];
            var blobName = segments[1];

            var container = _client.GetBlobContainerClient(containerName);
            var blob = container.GetBlobClient(blobName);

            var response = await blob.DownloadStreamingAsync(cancellationToken: ct);

            // Azure blob stream is non-seekable — copy to MemoryStream first
            var memoryStream = new MemoryStream();
            await response.Value.Content.CopyToAsync(memoryStream, ct);
            memoryStream.Position = 0;  // now safe to seek

            _logger.LogInformation("Downloaded blob: {BlobName}", blobName);

            return memoryStream;
        }

        // Save transcription result as JSON → returns result blob URL
        public async Task<string> SaveResultAsync(
            string jobId,
            TranscriptionResult result,
            CancellationToken ct = default)
        {
            var container = _client.GetBlobContainerClient(_resultsContainer);
            await container.CreateIfNotExistsAsync(
                PublicAccessType.None, cancellationToken: ct);

            var json = JsonSerializer.Serialize(
                result, new JsonSerializerOptions { WriteIndented = true });
            var blobName = $"{jobId}/result.json";
            var blob = container.GetBlobClient(blobName);

            await blob.UploadAsync(
                BinaryData.FromString(json),
                overwrite: true,
                cancellationToken: ct);

            _logger.LogInformation("Saved transcription result: {BlobName}", blobName);

            return blob.Uri.ToString();
        }

        // List all uploaded audio files
        public async Task<List<string>> ListAudioFilesAsync(
            CancellationToken ct = default)
        {
            var container = _client.GetBlobContainerClient(_audioContainer);
            var files = new List<string>();

            await foreach (var blob in container.GetBlobsAsync(
                cancellationToken: ct))
            {
                files.Add(blob.Name);
            }

            return files;
        }

        // Delete a blob
        public async Task DeleteAsync(
            string containerName,
            string blobName,
            CancellationToken ct = default)
        {
            var container = _client.GetBlobContainerClient(containerName);
            await container.GetBlobClient(blobName)
                .DeleteIfExistsAsync(cancellationToken: ct);

            _logger.LogInformation(
                "Deleted blob: {Container}/{BlobName}", containerName, blobName);
        }
    }
}