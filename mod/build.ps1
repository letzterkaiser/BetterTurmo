# Builds mod\EkranBridge.jar with the JDK on PATH (no Gradle/Forge toolchain needed: BetterQuesting is reached by reflection).
# Needs only Forge's universal jar for the @Mod annotation. Usage: .\build.ps1 [-Install]  (-Install copies it to the Prism DJ2 mods folder)
param([switch]$Install)
$here = $PSScriptRoot
$forge = "$env:APPDATA\PrismLauncher\libraries\net\minecraftforge\forge\1.12.2-14.23.5.2860\forge-1.12.2-14.23.5.2860-universal.jar"
$out = "$here\build"; Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $out | Out-Null
$files = Get-ChildItem "$here\src" -Recurse -Filter *.java | ForEach-Object FullName
javac --release 8 -Xlint:-options -cp $forge -d $out $files; if ($LASTEXITCODE) { throw "javac failed" }
Copy-Item "$here\mcmod.info" $out
jar cf "$here\EkranBridge.jar" -C $out .; if ($LASTEXITCODE) { throw "jar failed" }
"built $here\EkranBridge.jar ($([int](Get-Item "$here\EkranBridge.jar").Length) bytes)"
if ($Install) { $m = "$env:APPDATA\PrismLauncher\instances\Divine Journey 2\minecraft\mods"; Copy-Item "$here\EkranBridge.jar" $m -Force; "installed to $m (restart Minecraft)" }
