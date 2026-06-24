# VolgaAssessment — Project Setup & Run Guide

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 (or VS Code)
- An active Azure Storage Account
- Windows OS (required for NAudio MediaFoundation)

---

## Step 1: Clone & Open

```bash
git clone https://github.com/your-org/VolgaAssessment.git
cd VolgaAssessment
```

Open `VolgaAssessment.sln` in Visual Studio.

---

## Step 2: Configure `appsettings.json`

Open `VolgaAssessment/appsettings.json` and fill in your Azure Storage values:

```json
{
  "AzureBlobStorage": {
    "ConnectionString": "DefaultEndpointsProtocol=https;AccountName=YOUR_ACCOUNT_NAME;AccountKey=YOUR_ACCOUNT_KEY==;EndpointSuffix=core.windows.net",
    "AudioContainer": "audio-uploads",
    "ResultsContainer": "transcription-results"
  },
  "Whisper": {
    "ModelPath": "C:\\AudioApiModels\\ggml-base.bin"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### Where to get your Azure Connection String

1. Go to [portal.azure.com](https://portal.azure.com)
2. Open your **Storage Account**
3. Navigate to **Security + networking → Access keys**
4. Copy the **Connection string** under **key1**

It looks like:
```
DefaultEndpointsProtocol=https;AccountName=mystorageaccount;AccountKey=abc123...==;EndpointSuffix=core.windows.net
```

---

## Step 3: Download the Whisper Model

Run the following in **PowerShell as Administrator**:

```powershell
# Create the models directory
New-Item -ItemType Directory -Path "C:\AudioApiModels" -Force

# Download ggml-base model (~142 MB)
$url  = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin"
$dest = "C:\AudioApiModels\ggml-base.bin"

Write-Host "Downloading Whisper model..."
Invoke-WebRequest -Uri $url -OutFile $dest
Write-Host "Model saved to $dest"
```

Verify it downloaded correctly:

```powershell
Get-Item "C:\AudioApiModels\ggml-base.bin" | Select-Object Name, Length
# Expected: ggml-base.bin    ~147,964,211 bytes
```

---

## Step 4: Confirm Model Path in `appsettings.json`

Make sure the `Whisper:ModelPath` matches exactly where you saved the model:

```json
"Whisper": {
  "ModelPath": "C:\\AudioApiModels\\ggml-base.bin"
}
```

> Use double backslashes `\\` in JSON.

---

## Step 5: Restore NuGet Packages

In **Package Manager Console** (Tools → NuGet Package Manager → Package Manager Console):

```powershell
Install-Package Azure.Storage.Blobs
Install-Package Whisper.net
Install-Package Whisper.net.Runtime
Install-Package NAudio
Install-Package FFMpegCore
Install-Package Swashbuckle.AspNetCore
```

Or right-click the solution → **Restore NuGet Packages**.

---

## Step 6: Run the Project

Press **F5** in Visual Studio or:

```bash
dotnet run --project VolgaAssessment
```

Swagger UI will open at:
```
https://localhost:7008/swagger
```

---

## Step 7: Test the API

### Upload a file
```
POST /api/Transcription/upload
Body: form-data → file: [select your audio file]
```
Returns:
```json
{
  "blobUrl": "https://youraccount.blob.core.windows.net/audio-uploads/guid/file.m4a"
}
```

### Transcribe the uploaded file
```
POST /api/Transcription/transcribe
Body: { "blobUrl": "https://..." }
```
Returns:
```json
{
  "fullText": "Hello this is a test.",
  "segments": [
    { "text": "Hello this is a test.", "startTime": "00:00:00", "endTime": "00:00:02.500" }
  ],
  "processedAt": "2026-06-25T10:00:00Z"
}
```

### Or do both in one call
```
POST /api/Transcription/upload-and-transcribe
Body: form-data → file: [select your audio file]
```

---

## Supported Audio Formats

| Format | Extension |
|--------|-----------|
| WAV    | `.wav`    |
| MP3    | `.mp3`    |
| M4A    | `.m4a`    |
| AAC    | `.aac`    |
| FLAC   | `.flac`   |
| WMA    | `.wma`    |
| OGG    | `.ogg`    |

---

## Troubleshooting

| Error | Fix |
|-------|-----|
| `UnauthorizedAccessException` on models folder | Run PowerShell as Administrator and re-run Step 3 |
| `401 NoAuthenticationInformation` from Azure | Check your connection string in `appsettings.json` — ensure `AccountKey` is present |
| `NotSupportedException: Format X is not supported` | File format not detected correctly — rename file with correct extension |
| Swagger not loading | Ensure `ASPNETCORE_ENVIRONMENT` is set to `Development` |
| Model file not found | Verify path in `appsettings.json` matches exactly where `ggml-base.bin` was saved |

---

## Project Structure

```
VolgaAssessment/
├── Controllers/
│   └── TranscriptionController.cs   # API endpoints
├── Services/
│   ├── AudioNormalizer.cs           # Format detection & WAV conversion
│   ├── BlobStorageService.cs        # Azure Blob upload/download
│   └── WhisperTranscriber.cs        # Whisper.net transcription
├── Models/
│   └── TranscriptionModels.cs       # Request/response models
├── appsettings.json                 # ← configure this
└── Program.cs                       # Service registration
```