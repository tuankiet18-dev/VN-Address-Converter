# Tải dữ liệu nguồn (MIT) vào data/raw. Chạy từ thư mục gốc repo:  ./data/fetch-sources.ps1
$ErrorActionPreference = 'Stop'
$raw = Join-Path $PSScriptRoot 'raw'
New-Item -ItemType Directory -Force $raw | Out-Null

# 1) vietnamadminunits (MIT): danh mục 63 tỉnh, 34 tỉnh, ánh xạ cũ -> mới
$vau = 'https://raw.githubusercontent.com/tranngocminhhieu/vietnamadminunits/main/data/processed'
foreach ($f in @(
    'legacy_63-province-10040-ward_with_location.csv',
    '2025_34-province-3221-ward_with_location.csv',
    'convert_legacy_2025_with_location_and_default_ward.csv')) {
    Invoke-WebRequest "$vau/$f" -OutFile (Join-Path $raw $f)
}

# 2) vietnamese-provinces-database (MIT): tên hiện hành (cập nhật nghị quyết 2026)
$vpdVersion = 'v5.2.0'
Invoke-WebRequest "https://raw.githubusercontent.com/thanglequoc/vietnamese-provinces-database/$vpdVersion/json/full_json_generated_data_vn_units.json" `
    -OutFile (Join-Path $raw "vpd_$vpdVersion.json")

# 3) Ranh giới phường mới (GeoJSON, ~100 MB zip); IndexBuilder đọc thẳng từ zip
$gisZip = Join-Path $raw "vpd_${vpdVersion}_json.zip"
if (-not (Test-Path $gisZip)) {
    Invoke-WebRequest "https://vn-provinces-ds.thanglequoc.xyz/$vpdVersion/json/vn_provinces_json_dataset_$vpdVersion.zip" -OutFile $gisZip
}

Get-ChildItem $raw | Format-Table Name, Length
