# ModRar - publish to GitHub.
# Uploads the source, creates a release, and lets GitHub Actions build ModRar-Setup.exe in the cloud.
# Nothing has to be installed on this PC (no Visual Studio, no Git).

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$Root    = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Repo    = 'modrar'
$Version = '1.0.0'
$Tag     = "v$Version"
# same encrypted token as PC Panel's publish script (asked only once)
$TokenFile = Join-Path $env:APPDATA 'PC Panel\github-token.bin'
Add-Type -AssemblyName System.Security

function Say($t, $c = 'Gray') { Write-Host "  $t" -ForegroundColor $c }
function Fail($t) { Write-Host ""; Say "HATA / ERROR: $t" Red; Write-Host ""; Read-Host "  Kapatmak icin Enter"; exit 1 }

Write-Host ""
Say "ModRar $Version -> GitHub" Cyan
Say "----------------------------------------------"

# ---------------------------------------------------------------- token
$H = $null; $User = $null
function Try-Token($tok) {
    $h = @{ Authorization = "token $tok"; 'User-Agent' = 'modrar-publish'; Accept = 'application/vnd.github+json' }
    try {
        $r = Invoke-WebRequest -UseBasicParsing -Uri 'https://api.github.com/user' -Headers $h
        $scopes = "$($r.Headers['X-OAuth-Scopes'])"
        if ($scopes -notmatch '\brepo\b' -or $scopes -notmatch '\bworkflow\b') { return $null }
        $script:User = ($r.Content | ConvertFrom-Json).login
        return $h
    } catch { return $null }
}

if (Test-Path $TokenFile) {
    try {
        $plain = [Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($TokenFile), $null, 'CurrentUser'))
        $H = Try-Token $plain
        if ($H) { Say "Kayitli token kullaniliyor." Green } else { Remove-Item $TokenFile -Force }
    } catch { }
}
if (-not $H) {
    Say "1) Tarayicida token sayfasi acilacak. 'repo' ve 'workflow' kutulari isaretli gelir, oyle kalsin."
    Say "2) Expiration: istedigin sure. En alttaki yesil 'Generate token' butonuna bas."
    Say "3) 'ghp_' ile baslayan kodu kopyala, buraya sag tikla yapistir ve Enter'a bas (gorunmez, normal)."
    Write-Host ""
    Start-Process 'https://github.com/settings/tokens/new?scopes=repo,workflow&description=ModRar%20publish'
    $sec = Read-Host "  Token" -AsSecureString
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)).Trim()
    $H = Try-Token $plain
    if (-not $H) { Fail "Token gecersiz ya da 'repo' + 'workflow' izinleri yok." }
    Write-Host ""
    $ans = Read-Host "  Token bu PC'de sifreli saklansin mi? Bir dahakine sormam. (E/H)"
    if ($ans -match '^[eEyY]') {
        New-Item -ItemType Directory -Force (Split-Path $TokenFile) | Out-Null
        [IO.File]::WriteAllBytes($TokenFile, [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($plain), $null, 'CurrentUser'))
        Say "Saklandi (sadece senin Windows hesabin acabilir)." Green
    }
}
$plain = $null
Say "Giris yapildi: $User" Green

function Api($method, $url, $body = $null) {
    if ($url -notmatch '^https://') { $url = "https://api.github.com$url" }
    $req = @{ Method = $method; Uri = $url; Headers = $H }
    if ($body -ne $null) {
        $json = $body | ConvertTo-Json -Depth 20 -Compress
        $req.Body = [Text.Encoding]::UTF8.GetBytes($json)
        $req.ContentType = 'application/json; charset=utf-8'
    }
    Invoke-RestMethod @req
}

# ---------------------------------------------------------------- repo
try { Api GET "/repos/$User/$Repo" | Out-Null }
catch {
    Say "Depo olusturuluyor: $User/$Repo" Cyan
    Api POST '/user/repos' @{ name = $Repo; description = 'ModRar - fast, modern archive manager for Windows (RAR, ZIP, 7Z, TAR, ISO...). Liquid glass UI, right-click menu, offline installer.'; auto_init = $true; has_wiki = $false } | Out-Null
}
$ref = $null
for ($i = 0; $i -lt 15 -and -not $ref; $i++) { try { $ref = Api GET "/repos/$User/$Repo/git/ref/heads/main" } catch { Start-Sleep 2 } }
if (-not $ref) { Fail "Depo hazir olmadi, birazdan tekrar dene." }

# ---------------------------------------------------------------- source
$skipDirs = @('bin', 'obj', 'out', '.vs', '_release')
$files = Get-ChildItem $Root -Recurse -File -Force | Where-Object {
    $rel = $_.FullName.Substring($Root.Length + 1)
    $dirs = @($rel -split '[\\/]' | Select-Object -SkipLast 1)
    -not ($dirs | Where-Object { $skipDirs -contains $_ }) -and
    $_.Extension -notin @('.zip', '.user', '.suo') -and
    $_.Name -ne 'ModRar-Setup.exe'
}
Say "Kaynak kod yukleniyor ($($files.Count) dosya)..." Cyan
$tree = @(); $n = 0
foreach ($f in $files) {
    $n++
    $rel = $f.FullName.Substring($Root.Length + 1).Replace('\', '/')
    if ($rel -eq 'tools/build.yml') { $rel = '.github/workflows/build.yml' }   # the cloud build
    $blob = Api POST "/repos/$User/$Repo/git/blobs" @{ content = [Convert]::ToBase64String([IO.File]::ReadAllBytes($f.FullName)); encoding = 'base64' }
    $tree += @{ path = $rel; mode = '100644'; type = 'blob'; sha = $blob.sha }
    if ($n % 10 -eq 0) { Say "  $n / $($files.Count)" }
}
$t = Api POST "/repos/$User/$Repo/git/trees" @{ tree = $tree }
$c = Api POST "/repos/$User/$Repo/git/commits" @{ message = "ModRar $Version"; tree = $t.sha; parents = @($ref.object.sha) }
try { Api PATCH "/repos/$User/$Repo/git/refs/heads/main" @{ sha = $c.sha; force = $true } | Out-Null }
catch { Fail "Kod yuklenemedi. Token'da 'workflow' izni olmayabilir. ($($_.Exception.Message))" }
try { Api PUT "/repos/$User/$Repo/topics" @{ names = @('windows', 'archive', 'rar', 'zip', '7zip', 'wpf', 'compression') } | Out-Null } catch { }
Say "Kaynak kod yuklendi." Green

# ---------------------------------------------------------------- release -> cloud build
$notes = @"
## ModRar $Version

Fast, modern archive manager for Windows 10 and 11.

- Opens **RAR (RAR5 too), ZIP, 7Z, TAR, GZ, XZ, BZ2, ISO, CAB, WIM, ZST** and more; creates **7Z, ZIP, TAR, TAR.GZ/XZ/BZ2**
- AES-256 passwords (also hiding file names), split archives, self-extracting .exe, solid archives, compression levels and methods, CPU threads
- Archive browser with search, sorting, drag & drop in and out, open files directly, add / delete / rename inside 7Z and ZIP
- Test archives, benchmark, live progress with speed / time left, pause / background / cancel
- Right-click menu in File Explorer (Compress / Extract), file associations
- Liquid glass design, dark and light theme, English and Turkish
- Offline installer with uninstall that leaves no trace

**Download** ``ModRar-Setup.exe`` and run it. (``ModRar-Portable.zip`` = no install.)

If Windows shows *"Windows protected your PC"*: click **More info → Run anyway** (the app isn't code-signed yet).

Engine: 7-Zip by Igor Pavlov (GNU LGPL). RAR archives can be extracted but not created (unRAR restriction).
"@
try {
    $old = Api GET "/repos/$User/$Repo/releases/tags/$Tag"
    Api DELETE "/repos/$User/$Repo/releases/$($old.id)" | Out-Null
    try { Api DELETE "/repos/$User/$Repo/git/refs/tags/$Tag" | Out-Null } catch { }
    Start-Sleep 2
} catch { }
$started = (Get-Date).ToUniversalTime().AddSeconds(-30)
Api POST "/repos/$User/$Repo/releases" @{ tag_name = $Tag; target_commitish = 'main'; name = "ModRar $Version"; body = $notes } | Out-Null
Say "Surum olusturuldu: $Tag. GitHub simdi ModRar'i derliyor (2-4 dk)..." Cyan

$run = $null
for ($i = 0; $i -lt 90; $i++) {
    Start-Sleep 10
    try {
        $runs = Api GET "/repos/$User/$Repo/actions/runs?event=release&per_page=5"
        $run = $runs.workflow_runs | Where-Object { [DateTime]::Parse($_.created_at).ToUniversalTime() -ge $started } | Select-Object -First 1
    } catch { }
    if ($run) {
        Write-Host ("`r  Durum: {0,-12} ({1} sn)   " -f $run.status, (($i + 1) * 10)) -NoNewline
        if ($run.status -eq 'completed') { break }
    } else { Write-Host ("`r  Derleme sirada bekliyor... ({0} sn)   " -f (($i + 1) * 10)) -NoNewline }
}
Write-Host ""
if (-not $run -or $run.status -ne 'completed') { Fail "Derleme zaman asimina ugradi. Bak: https://github.com/$User/$Repo/actions" }
if ($run.conclusion -ne 'success') {
    Start-Process $run.html_url
    Fail "Bulut derlemesi basarisiz oldu ($($run.conclusion)). Ayrinti tarayicida acildi: $($run.html_url)"
}
Say "Derleme basarili!" Green

$rel = Api GET "/repos/$User/$Repo/releases/tags/$Tag"
$setup = $rel.assets | Where-Object { $_.name -eq 'ModRar-Setup.exe' } | Select-Object -First 1
if ($setup) {
    $dest = Join-Path $env:USERPROFILE 'Downloads\ModRar-Setup.exe'
    Invoke-WebRequest -UseBasicParsing -Uri $setup.browser_download_url -OutFile $dest
    Say "Kurulum indirildi: Indirilenler\ModRar-Setup.exe" Green
    Start-Process explorer.exe "/select,`"$dest`""
}

Write-Host ""
Say "TAMAMLANDI!  https://github.com/$User/$Repo/releases/tag/$Tag" Green
Write-Host ""
Read-Host "  Kapatmak icin Enter"
