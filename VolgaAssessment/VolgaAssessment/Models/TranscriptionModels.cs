namespace VolgaAssessment.Models
{
    // Models/TranscriptionModels.cs
    public record TranscriptionSegment
    {
        public string Text { get; init; } = "";
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }
    }

    public record TranscriptionResult
    {
        public string JobId { get; init; } = "";
        public string FullText { get; init; } = "";
        public List<TranscriptionSegment> Segments { get; init; } = [];
        public string AudioBlobUrl { get; init; } = "";
        public string ResultBlobUrl { get; init; } = "";
        public DateTimeOffset ProcessedAt { get; init; }
        public string Status { get; init; } = "Completed";
    }

    public record TranscribeRequest
    {
        public string BlobUrl { get; init; } = "";   // transcribe already-uploaded file
    }
}
