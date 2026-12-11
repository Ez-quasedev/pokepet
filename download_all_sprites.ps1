$ErrorActionPreference = 'Continue'
$root = 'C:\Users\eliezer.antonio\.gemini\antigravity\scratch\pokemon-pet\sprites'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
[Net.ServicePointManager]::DefaultConnectionLimit = 16

$base = 'https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/versions'

# 48 iconic Pokemon + full evolution lines
$ids = @(
    172, 25, 26,          # Pichu -> Pikachu -> Raichu
    4, 5, 6,              # Charmander -> Charmeleon -> Charizard
    1, 2, 3,              # Bulbasaur -> Ivysaur -> Venusaur
    7, 8, 9,              # Squirtle -> Wartortle -> Blastoise
    133, 134, 135, 136, 196, 197, # Eevee + Vaporeon, Jolteon, Flareon, Espeon, Umbreon
    92, 93, 94,           # Gastly -> Haunter -> Gengar
    147, 148, 149,        # Dratini -> Dragonair -> Dragonite
    129, 130,             # Magikarp -> Gyarados
    258, 259, 260,        # Mudkip -> Marshtomp -> Swampert
    255, 256, 257,        # Torchic -> Combusken -> Blaziken
    252, 253, 254,        # Treecko -> Grovyle -> Sceptile
    447, 448,             # Riolu -> Lucario
    280, 281, 282,        # Ralts -> Kirlia -> Gardevoir
    155, 156, 157,        # Cyndaquil -> Quilava -> Typhlosion
    39, 40,               # Jigglypuff -> Wigglytuff
    54, 55,               # Psyduck -> Golduck
    52, 53,               # Meowth -> Persian
    58, 59,               # Growlithe -> Arcanine
    143, 151, 150, 249, 384 # Snorlax, Mew, Mewtwo, Lugia, Rayquaza
)

foreach ($sub in @('hgss', 'gba', 'emerald', 'gbc')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $root $sub) | Out-Null
}

$wc = New-Object System.Net.WebClient
function Fetch-First($urls, $dest) {
    if ((Test-Path $dest) -and ((Get-Item $dest).Length -gt 100)) { return $true }
    foreach ($u in $urls) {
        try {
            $wc.DownloadFile($u, $dest)
            if ((Test-Path $dest) -and ((Get-Item $dest).Length -gt 100)) { return $true }
        } catch {
        }
    }
    return $false
}

$total = $ids.Count
$idx = 0
foreach ($id in $ids) {
    $idx++
    # 1. HGSS (80x80 high-detail pixel art - covers Gen 1-4!)
    Fetch-First @("$base/generation-iv/heartgold-soulsilver/$id.png") (Join-Path $root "hgss\$id.png") | Out-Null
    Fetch-First @("$base/generation-iv/heartgold-soulsilver/shiny/$id.png") (Join-Path $root "hgss\${id}_shiny.png") | Out-Null

    # 2. GBA FireRed/LeafGreen (fallback Emerald -> HGSS)
    Fetch-First @(
        "$base/generation-iii/firered-leafgreen/$id.png",
        "$base/generation-iii/emerald/$id.png",
        "$base/generation-iv/heartgold-soulsilver/$id.png"
    ) (Join-Path $root "gba\$id.png") | Out-Null
    Fetch-First @(
        "$base/generation-iii/firered-leafgreen/shiny/$id.png",
        "$base/generation-iii/emerald/shiny/$id.png",
        "$base/generation-iv/heartgold-soulsilver/shiny/$id.png"
    ) (Join-Path $root "gba\${id}_shiny.png") | Out-Null

    # 3. GBA Emerald (fallback HGSS for Gen 4 like Riolu/Lucario)
    Fetch-First @(
        "$base/generation-iii/emerald/$id.png",
        "$base/generation-iv/heartgold-soulsilver/$id.png"
    ) (Join-Path $root "emerald\$id.png") | Out-Null
    Fetch-First @(
        "$base/generation-iii/emerald/shiny/$id.png",
        "$base/generation-iv/heartgold-soulsilver/shiny/$id.png"
    ) (Join-Path $root "emerald\${id}_shiny.png") | Out-Null

    # 4. GBC Crystal transparent (fallback Emerald -> HGSS)
    Fetch-First @(
        "$base/generation-ii/crystal/transparent/$id.png",
        "$base/generation-iii/emerald/$id.png",
        "$base/generation-iv/heartgold-soulsilver/$id.png"
    ) (Join-Path $root "gbc\$id.png") | Out-Null
    Fetch-First @(
        "$base/generation-ii/crystal/transparent/shiny/$id.png",
        "$base/generation-iii/emerald/shiny/$id.png",
        "$base/generation-iv/heartgold-soulsilver/shiny/$id.png"
    ) (Join-Path $root "gbc\${id}_shiny.png") | Out-Null

    # 5. BW Animated GIF (covers Gen 1-5!)
    Fetch-First @("$base/generation-v/black-white/animated/$id.gif") (Join-Path $root "$id.gif") | Out-Null
    Fetch-First @("$base/generation-v/black-white/animated/shiny/$id.gif") (Join-Path $root "${id}_shiny.gif") | Out-Null
}
$wc.Dispose()

foreach ($sub in @('hgss', 'gba', 'emerald', 'gbc')) {
    $c = (Get-ChildItem (Join-Path $root $sub) -Filter '*.png').Count
    Write-Output "${sub}: $c PNGs"
}
$gifCount = (Get-ChildItem $root -Filter '*.gif').Count
Write-Output "bw_gif: $gifCount GIFs"
Write-Output "Expected per style: $($ids.Count * 2)"
