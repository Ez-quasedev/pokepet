$dir = 'C:\Users\eliezer.antonio\.gemini\antigravity\scratch\pokemon-pet\sprites'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$base = 'https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/versions/generation-v/black-white/animated'
$ids = @(25, 4, 1, 7, 133, 94, 143, 39, 258, 151)
foreach ($id in $ids) {
    $normal = Join-Path $dir "$id.gif"
    $shiny = Join-Path $dir "${id}_shiny.gif"
    Invoke-WebRequest -Uri "$base/$id.gif" -OutFile $normal -UseBasicParsing
    Invoke-WebRequest -Uri "$base/shiny/$id.gif" -OutFile $shiny -UseBasicParsing
}
$count = (Get-ChildItem $dir -Filter *.gif).Count
Write-Output "Downloaded $count animated GIF sprites."
