# Build + deploy API lên AWS (ap-southeast-1). Chạy từ thư mục gốc repo:
#   ./scripts/deploy.ps1            # deploy
#   ./scripts/deploy.ps1 -SynthOnly # chỉ sinh CloudFormation, không deploy
# Cần: .NET 10 SDK, Node.js (npx), AWS credentials, account đã `cdk bootstrap`, và data/index đã build.
param([switch]$SynthOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'artifacts/api'

foreach ($f in 'index.json.gz', 'wards.wkb.bin') {
    if (-not (Test-Path (Join-Path $root "data/index/$f"))) {
        throw "Thiếu data/index/$f. Chạy ./data/fetch-sources.ps1 rồi dotnet run --project src/VnAddr.IndexBuilder -c Release"
    }
}

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish (Join-Path $root 'src/VnAddr.Api') -c Release -r linux-x64 --self-contained false -o $out
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish thất bại' }
New-Item -ItemType Directory -Force (Join-Path $out 'data') | Out-Null
Copy-Item (Join-Path $root 'data/index/index.json.gz'), (Join-Path $root 'data/index/wards.wkb.bin') (Join-Path $out 'data')

Push-Location (Join-Path $root 'infra')
try {
    if ($SynthOnly) { npx --yes aws-cdk@2 synth --quiet }
    else { npx --yes aws-cdk@2 deploy --require-approval never }
    if ($LASTEXITCODE -ne 0) { throw 'cdk thất bại' }
}
finally { Pop-Location }
