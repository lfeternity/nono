[CmdletBinding()]
param([switch]$StageOnly)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
$Version = "1.0.48"

$projectRoot = Split-Path -Parent $PSScriptRoot
$standaloneProject = Join-Path $projectRoot "standalone\NoNoStandalone.csproj"
$releaseRoot = Join-Path $projectRoot "release"
$installerProject = Join-Path $PSScriptRoot "NoNoInstaller.wixproj"
$setupProject = Join-Path $PSScriptRoot "NoNoSetup.csproj"
$packageAppDirectory = (Join-Path $PSScriptRoot "obj\package-app\$Version") + [IO.Path]::DirectorySeparatorChar
$packageIntermediateDirectory = (Join-Path $PSScriptRoot "obj\package-build\$Version") + [IO.Path]::DirectorySeparatorChar
$packageStageDirectory = Join-Path $PSScriptRoot "obj\windows-release\$Version"
$msiOutputDirectory = Join-Path $packageStageDirectory "msi"
$setupOutputDirectory = Join-Path $packageStageDirectory "setup"

dotnet build $standaloneProject -c Release "-p:OutDir=$packageAppDirectory" "-p:IntermediateOutputPath=$packageIntermediateDirectory"
if ($LASTEXITCODE -ne 0) {
    throw "NoNo application build failed."
}

$standaloneExecutable = Join-Path $packageAppDirectory "NoNo-Standalone.exe"
$selfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--self-test" -WindowStyle Hidden -Wait -PassThru
if ($selfTest.ExitCode -ne 0) {
    throw "NoNo application self-test failed with exit code $($selfTest.ExitCode)."
}

$screenTranslationSelfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--screen-translation-self-test" -WindowStyle Hidden -Wait -PassThru
if ($screenTranslationSelfTest.ExitCode -ne 0) {
    $screenTranslationLog = Join-Path (Split-Path -Parent $standaloneExecutable) "NoNo-ScreenTranslation.selftest.log"
    $details = if (Test-Path -LiteralPath $screenTranslationLog) { Get-Content -LiteralPath $screenTranslationLog -Raw } else { "No log was produced." }
    throw "NoNo screen translation self-test failed with exit code $($screenTranslationSelfTest.ExitCode).`n$details"
}

$quickTranslationSelfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--quick-translation-self-test" -WindowStyle Hidden -Wait -PassThru
if ($quickTranslationSelfTest.ExitCode -ne 0) {
    $quickTranslationLog = Join-Path (Split-Path -Parent $standaloneExecutable) "NoNo-QuickTranslation.selftest.log"
    $details = if (Test-Path -LiteralPath $quickTranslationLog) { Get-Content -LiteralPath $quickTranslationLog -Raw } else { "No log was produced." }
    throw "NoNo quick translation self-test failed with exit code $($quickTranslationSelfTest.ExitCode).$([Environment]::NewLine)$details"
}

$hotspotsSelfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--hotspots-self-test" -WindowStyle Hidden -Wait -PassThru
if ($hotspotsSelfTest.ExitCode -ne 0) {
    $hotspotsLog = Join-Path (Split-Path -Parent $standaloneExecutable) "NoNo-Hotspots.selftest.log"
    $details = if (Test-Path -LiteralPath $hotspotsLog) { Get-Content -LiteralPath $hotspotsLog -Raw } else { "No log was produced." }
    throw "NoNo hotspots self-test failed with exit code $($hotspotsSelfTest.ExitCode).$([Environment]::NewLine)$details"
}

$clipboardOcrSelfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--clipboard-ocr-self-test" -WindowStyle Hidden -Wait -PassThru
if ($clipboardOcrSelfTest.ExitCode -ne 0) {
    $clipboardOcrLog = Join-Path (Split-Path -Parent $standaloneExecutable) "NoNo-ClipboardOcr.selftest.log"
    $details = if (Test-Path -LiteralPath $clipboardOcrLog) { Get-Content -LiteralPath $clipboardOcrLog -Raw } else { "No log was produced." }
    throw "NoNo clipboard OCR self-test failed with exit code $($clipboardOcrSelfTest.ExitCode).`n$details"
}

$ocrWorkerSelfTest = Start-Process -FilePath $standaloneExecutable -ArgumentList "--ocr-worker-self-test" -WindowStyle Hidden -Wait -PassThru
if ($ocrWorkerSelfTest.ExitCode -ne 0) {
    $ocrWorkerLog = Join-Path (Split-Path -Parent $standaloneExecutable) "NoNo-OcrWorker.selftest.log"
    $details = if (Test-Path -LiteralPath $ocrWorkerLog) { Get-Content -LiteralPath $ocrWorkerLog -Raw } else { "No log was produced." }
    throw "NoNo OCR worker self-test failed with exit code $($ocrWorkerSelfTest.ExitCode).`n$details"
}

$appDirectory = Split-Path -Parent $standaloneExecutable
if (-not (Test-Path -LiteralPath (Join-Path $appDirectory "HtmlAgilityPack.dll") -PathType Leaf)) {
    throw "GitHub Trending HTML parser is missing from the application payload."
}
$requiredScreenTranslationFiles = @(
    "THIRD-PARTY-NOTICES.txt",
    "OpenCvSharp.dll",
    "Sdcb.PaddleInference.dll",
    "Sdcb.PaddleOCR.dll",
    "Sdcb.PaddleOCR.Models.Local.dll",
    "Sdcb.PaddleOCR.Models.LocalV5.dll",
    "Sdcb.PaddleOCR.Models.Shared.dll",
    "System.Buffers.dll",
    "System.Memory.dll",
    "System.Numerics.Vectors.dll",
    "System.Runtime.CompilerServices.Unsafe.dll",
    "YamlDotNet.dll",
    "dll\x64\common.dll",
    "dll\x64\onnxruntime.dll",
    "dll\x64\onnxruntime_providers_shared.dll",
    "dll\x64\libiomp5md.dll",
    "dll\x64\mkldnn.dll",
    "dll\x64\mklml.dll",
    "dll\x64\OpenCvSharpExtern.dll",
    "dll\x64\paddle2onnx.dll",
    "dll\x64\paddle_inference_c.dll",
    "dll\x64\phi.dll",
    "ocr-models\README.md",
    "ocr-models\PP-OCRv5_server_det_infer\inference.json",
    "ocr-models\PP-OCRv5_server_det_infer\inference.pdiparams",
    "ocr-models\PP-OCRv5_server_det_infer\inference.yml",
    "ocr-models\PP-OCRv5_server_rec_infer\inference.json",
    "ocr-models\PP-OCRv5_server_rec_infer\inference.pdiparams",
    "ocr-models\PP-OCRv5_server_rec_infer\inference.yml",
    "ocr-models\PP-OCRv5_server_rec_infer\ppocrv5_server_dict.txt",
    "ocr-models\en_PP-OCRv5_mobile_rec_infer\inference.json",
    "ocr-models\en_PP-OCRv5_mobile_rec_infer\inference.pdiparams",
    "ocr-models\en_PP-OCRv5_mobile_rec_infer\inference.yml",
    "ocr-models\en_PP-OCRv5_mobile_rec_infer\en_ppocrv5_dict.txt"
)
$missingScreenTranslationFiles = @($requiredScreenTranslationFiles | Where-Object {
    -not (Test-Path -LiteralPath (Join-Path $appDirectory $_) -PathType Leaf)
})
if ($missingScreenTranslationFiles.Count -gt 0) {
    throw "Screen translation runtime payload is incomplete: $($missingScreenTranslationFiles -join ', ')"
}

# Keep intermediate packages outside of the delivery directory.
dotnet build $installerProject -c Release -t:Rebuild -p:ProductVersion=$Version "-p:AppDir=$appDirectory" "-p:OutputPath=$msiOutputDirectory"
if ($LASTEXITCODE -ne 0) {
    throw "NoNo MSI build failed."
}

$msi = Get-ChildItem -LiteralPath $msiOutputDirectory -Recurse -File -Filter "NoNo-Desktop-Pet-$Version-x64.msi" |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1
if ($null -eq $msi) {
    throw "The MSI build completed but the expected package was not found."
}

$hash = Get-FileHash -LiteralPath $msi.FullName -Algorithm SHA256

dotnet build $setupProject -c Release -t:Rebuild -p:ProductVersion=$Version "-p:MsiPath=$($msi.FullName)" "-p:OutputPath=$setupOutputDirectory"
if ($LASTEXITCODE -ne 0) {
    throw "NoNo EXE installer build failed."
}

$setupFileName = "NoNo-Desktop-Pet-Setup-$Version-x64.exe"
$setupPath = Join-Path $setupOutputDirectory $setupFileName
if (-not (Test-Path -LiteralPath $setupPath -PathType Leaf)) {
    throw "The EXE installer build completed but the expected package was not found."
}

$bundleVerifyRoot = Join-Path $PSScriptRoot ("obj\bundle-verify-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $bundleVerifyRoot | Out-Null
$bundledMsiPath = Join-Path $bundleVerifyRoot $msi.Name
$payloadExtraction = Start-Process -FilePath $setupPath -ArgumentList "--extract-payload `"$bundledMsiPath`"" -WindowStyle Hidden -Wait -PassThru
if ($payloadExtraction.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $bundledMsiPath -PathType Leaf)) {
    throw "NoNo EXE installer payload extraction failed with exit code $($payloadExtraction.ExitCode)."
}
$bundledMsiHash = Get-FileHash -LiteralPath $bundledMsiPath -Algorithm SHA256
if (-not [String]::Equals($hash.Hash, $bundledMsiHash.Hash, [StringComparison]::OrdinalIgnoreCase)) {
    throw "NoNo EXE installer contains an unexpected MSI payload."
}
$setupUiSelfTest = Start-Process -FilePath $setupPath -ArgumentList "--ui-self-test" -WindowStyle Hidden -Wait -PassThru
if ($setupUiSelfTest.ExitCode -ne 0) {
    throw "NoNo EXE installer UI self-test failed with exit code $($setupUiSelfTest.ExitCode)."
}
$setup = Get-Item -LiteralPath $setupPath
$setupHash = Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256

Write-Host "Built EXE installer: $($setup.FullName)"
Write-Host "EXE installer SHA256: $($setupHash.Hash)"
if ($StageOnly) { return }

New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null
$deliveryPath = Join-Path $releaseRoot "NoNo-Standalone.exe"
$otherPackages = @(Get-ChildItem -LiteralPath $releaseRoot -File -Force | Where-Object {
    $_.Extension -in ".exe", ".msi" -and $_.FullName -ne $deliveryPath
})
if ($otherPackages.Count -gt 0) {
    throw "Unexpected packages in release: $($otherPackages.Name -join ', ')"
}

$pendingPath = Join-Path $releaseRoot (".nono-" + [Guid]::NewGuid().ToString("N") + ".pending")
try {
    Copy-Item -LiteralPath $setupPath -Destination $pendingPath
    if ((Get-FileHash -LiteralPath $pendingPath -Algorithm SHA256).Hash -ne $setupHash.Hash) {
        throw "The copied EXE does not match the verified installer."
    }
    if (Test-Path -LiteralPath $deliveryPath -PathType Leaf) {
        [IO.File]::Replace($pendingPath, $deliveryPath, [NullString]::Value)
    } else {
        [IO.File]::Move($pendingPath, $deliveryPath)
    }
} finally {
    if (Test-Path -LiteralPath $pendingPath) { Remove-Item -LiteralPath $pendingPath -Force }
}
Write-Host "Published: $deliveryPath"
