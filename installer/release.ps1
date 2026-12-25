# Usage: .\release.ps1   -> builds, signs and publishes the version in app\BetterTurmo.csproj (needs gh, Inno Setup 6 and the update key).
# Releases are made on the maintainer's PC on purpose: the signing key never goes to GitHub, so a stolen GitHub account cannot ship an update.
# The key is $HOME\.betterturmo\update-key.pem. Keep a backup: without it, installed copies cannot update themselves any more.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $repo = 'letzterkaiser/BetterTurmo'; Set-Location "$here\.."
$version = ([xml](Get-Content app\BetterTurmo.csproj -Raw)).SelectSingleNode('//Version').InnerText; $tag = "v$version"
if (git status --porcelain) { throw 'Commit your changes first.' }
git fetch -q origin main
if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Push main first.' }
if (git ls-remote --tags origin "refs/tags/$tag") { throw "$tag exists already: raise <Version>." }

Remove-Item "$here\Output" -Recurse -Force -ErrorAction SilentlyContinue
& "$here\build.ps1" $version | Select-Object -Last 3
$setup = "$here\Output\BetterTurmo-Setup-$version.exe"; $sig = "$setup.sig"

# The signature covers the version as well as the file, so an old signed setup cannot be passed off as a new one (same text as Updates.Signed).
$text = [Text.Encoding]::UTF8.GetBytes("BetterTurmo $tag`n" + (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant())
$key = [Security.Cryptography.ECDsa]::Create(); $key.ImportFromPem((Get-Content "$HOME\.betterturmo\update-key.pem" -Raw))
[IO.File]::WriteAllText($sig, [Convert]::ToBase64String($key.SignData($text, [Security.Cryptography.HashAlgorithmName]::SHA256)))
$inApp = [regex]::Match((Get-Content app\Updates.cs -Raw), 'PublicKey = "([^"]+)"').Groups[1].Value
if ([Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo()) -ne $inApp) { throw 'This key does not match the public key in Updates.cs.' }

git tag $tag; git push -q origin $tag
gh release create $tag $setup $sig mod\EkranBridge.jar --repo $repo --verify-tag --title "BetterTurmo $tag" --generate-notes
if ($LASTEXITCODE) { throw 'gh release create failed' }
