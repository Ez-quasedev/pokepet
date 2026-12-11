$ErrorActionPreference = 'Continue'
$root = 'C:\Users\eliezer.antonio\.gemini\antigravity\scratch\pokemon-pet\sprites'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$base = 'https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/versions'
$ids = @(25, 4, 1, 7, 133, 94, 143, 39, 258, 151)

function Download-IfExists($url, $dest) {
    try {
        Invoke-WebRequest -Uri $url -OutFile $dest -UseBasicParsing -ErrorAction Stop
        return $true
    } catch {
        return $false
    }
}

# 1. GBA (FireRed/LeafGreen for Gen 1, Emerald fallback for Mudkip #258)
$gbaDir = Join-Path $root 'gba'
New-Item -ItemType Directory -Force -Path $gbaDir | Out-Null
foreach ($id in $ids) {
    $ok = Download-IfExists "$base/generation-iii/firered-leafgreen/$id.png" (Join-Path $gbaDir "$id.png")
    if (-not $ok) {
        Download-IfExists "$base/generation-iii/emerald/$id.png" (Join-Path $gbaDir "$id.png") | Out-Null
    }
    $okS = Download-IfExists "$base/generation-iii/firered-leafgreen/shiny/$id.png" (Join-Path $gbaDir "${id}_shiny.png")
    if (-not $okS) {
        Download-IfExists "$base/generation-iii/emerald/shiny/$id.png" (Join-Path $gbaDir "${id}_shiny.png") | Out-Null
    }
}

# 2. Emerald (pure GBA Emerald style)
$emDir = Join-Path $root 'emerald'
New-Item -ItemType Directory -Force -Path $emDir | Out-Null
foreach ($id in $ids) {
    Download-IfExists "$base/generation-iii/emerald/$id.png" (Join-Path $emDir "$id.png") | Out-Null
    Download-IfExists "$base/generation-iii/emerald/shiny/$id.png" (Join-Path $emDir "${id}_shiny.png") | Out-Null
}

# 3. HGSS (80x80 ultra-detailed handheld pixel art)
$hgssDir = Join-Path $root 'hgss'
New-Item -ItemType Directory -Force -Path $hgssDir | Out-Null
foreach ($id in $ids) {
    Download-IfExists "$base/generation-iv/heartgold-soulsilver/$id.png" (Join-Path $hgssDir "$id.png") | Out-Null
    Download-IfExists "$base/generation-iv/heartgold-soulsilver/shiny/$id.png" (Join-Path $hgssDir "${id}_shiny.png") | Out-Null
}

# 4. GBC Crystal (classic Game Boy Color transparent)
$gbcDir = Join-Path $root 'gbc'
New-Item -ItemType Directory -Force -Path $gbcDir | Out-Null
foreach ($id in $ids) {
    $ok = Download-IfExists "$base/generation-ii/crystal/transparent/$id.png" (Join-Path $gbcDir "$id.png")
    if (-not $ok) {
        Download-IfExists "$base/generation-iii/emerald/$id.png" (Join-Path $gbcDir "$id.png") | Out-Null
    }
    $okS = Download-IfExists "$base/generation-ii/crystal/transparent/shiny/$id.png" (Join-Path $gbcDir "${id}_shiny.png")
    if (-not $okS) {
        Download-IfExists "$base/generation-iii/emerald/shiny/$id.png" (Join-Path $gbcDir "${id}_shiny.png") | Out-Null
    }
}

foreach ($sub in @('gba', 'emerald', 'hgss', 'gbc')) {
    $c = (Get-ChildItem (Join-Path $root $sub) -Filter '*.png' -ErrorAction SilentlyContinue).Count
    Write-Output "${sub}: $c PNG sprites"
}
