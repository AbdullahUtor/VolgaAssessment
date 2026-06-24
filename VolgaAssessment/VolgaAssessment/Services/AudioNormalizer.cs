using NAudio.Wave;

namespace VolgaAssessment.Services
{
    public enum AudioFormat
    {
        Wav,
        Mp3,
        Ogg,
        M4a,
        Flac,
        Unknown
    }

    public class AudioNormalizer
    {
        private const int TargetSampleRate = 16000;
        private const int TargetBits = 16;
        private const int TargetChannels = 1; // mono

        public async Task<Stream> ToWavAsync(
            Stream input, AudioFormat format, CancellationToken ct = default)
        {
            var output = new MemoryStream();

            switch (format)
            {
                case AudioFormat.Wav:
                    await ConvertWithMediaFoundationAsync(input, output, ct);
                    break;

                case AudioFormat.Mp3:
                    await ConvertMp3Async(input, output, ct);
                    break;

                case AudioFormat.M4a:
                case AudioFormat.Flac:
                case AudioFormat.Ogg:
                case AudioFormat.Unknown:
                    // MediaFoundationReader handles M4A, AAC, FLAC, WMA, and more
                    await ConvertWithMediaFoundationAsync(input, output, ct);
                    break;

                default:
                    throw new NotSupportedException(
                        $"Format {format} is not supported.");
            }

            output.Position = 0;
            return output;
        }

        // Handles WAV, M4A, AAC, WMA, FLAC — anything Windows Media Foundation supports
        private async Task ConvertWithMediaFoundationAsync(
            Stream input, MemoryStream output, CancellationToken ct)
        {
            // MediaFoundationReader needs a temp file — it doesn't support streams directly
            var tempFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.tmp");

            try
            {
                // Write input stream to temp file
                await using (var fs = File.Create(tempFile))
                    await input.CopyToAsync(fs, ct);

                await Task.Run(() =>
                {
                    using var reader = new MediaFoundationReader(tempFile);
                    using var resampler = new MediaFoundationResampler(
                        reader,
                        new WaveFormat(TargetSampleRate, TargetBits, TargetChannels));

                    resampler.ResamplerQuality = 60;
                    WaveFileWriter.WriteWavFileToStream(output, resampler);
                }, ct);
            }
            finally
            {
                // Always clean up temp file
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        // MP3 can be decoded directly from stream — no temp file needed
        private async Task ConvertMp3Async(
            Stream input, MemoryStream output, CancellationToken ct)
        {
            await Task.Run(() =>
            {
                using var mp3Reader = new Mp3FileReader(input);
                using var resampler = new MediaFoundationResampler(
                    mp3Reader,
                    new WaveFormat(TargetSampleRate, TargetBits, TargetChannels));

                resampler.ResamplerQuality = 60;
                WaveFileWriter.WriteWavFileToStream(output, resampler);
            }, ct);
        }
    }

    public static class AudioFormatDetector
    {
        public static AudioFormat Detect(string fileName, Stream stream)
        {
            if (stream.CanSeek)
            {
                var header = new byte[12];
                stream.Read(header, 0, header.Length);
                stream.Position = 0;

                // WAV: "RIFF"
                if (header[0] == 0x52 && header[1] == 0x49 &&
                    header[2] == 0x46 && header[3] == 0x46)
                    return AudioFormat.Wav;

                // MP3: ID3 tag or sync bytes
                if (header[0] == 0x49 && header[1] == 0x44 && header[2] == 0x33)
                    return AudioFormat.Mp3;
                if (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0)
                    return AudioFormat.Mp3;

                // OGG: "OggS"
                if (header[0] == 0x4F && header[1] == 0x67 &&
                    header[2] == 0x67 && header[3] == 0x53)
                    return AudioFormat.Ogg;

                // M4A/MP4: ftyp box at offset 4
                if (header[4] == 0x66 && header[5] == 0x74 &&
                    header[6] == 0x79 && header[7] == 0x70)
                    return AudioFormat.M4a;
            }

            // Fallback to extension
            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".wav" => AudioFormat.Wav,
                ".mp3" => AudioFormat.Mp3,
                ".ogg" => AudioFormat.Ogg,
                ".m4a" => AudioFormat.M4a,
                ".aac" => AudioFormat.M4a,  // AAC same pipeline as M4A
                ".flac" => AudioFormat.Flac,
                ".wma" => AudioFormat.M4a,  // WMA also via MediaFoundation
                _ => AudioFormat.Unknown
            };
        }
    }
}