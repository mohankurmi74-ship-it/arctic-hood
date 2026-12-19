$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location $PSScriptRoot
if(!$env:ANDROID_HOME){$env:ANDROID_HOME=Join-Path $env:USERPROFILE 'AppData\Local\Android\Sdk'}
$env:JAVA_HOME='C:\Program Files\Android\Android Studio\jbr'
$env:PATH="$env:JAVA_HOME\bin;$env:PATH"
$tools="$env:ANDROID_HOME\build-tools\36.0.0"
$api="$env:ANDROID_HOME\platforms\android-37.0\android.jar"
$out='app\build\outputs\apk\debug\Arctic-hood.apk'
$work='build\mobile'
New-Item -ItemType Directory -Force -Path "$work\classes","$work\dex",(Split-Path $out) | Out-Null
if (Get-Command node -ErrorAction SilentlyContinue) { node export-themes.cjs }
elseif (!(Test-Path app/src/main/assets/themes.js)) { throw 'Missing themes.js and Node.js not found' }
if(!(Test-Path app/src/main/assets/trail.bin)){java '-Djava.awt.headless=true' -Xmx256m PackTrail.java}
& "$tools\aapt2.exe" compile --dir app/src/main/res -o "$work\res.zip"
& "$tools\aapt2.exe" link -o "$work\unsigned.apk" --manifest app/src/main/AndroidManifest.xml -I $api -A app/src/main/assets --java "$work\gen" -0 wav -0 bin --min-sdk-version 24 --target-sdk-version 35 --version-code 13 --version-name 2.6.2 --auto-add-overlay -R "$work\res.zip"
$sources=(Get-ChildItem app/src/main/java -Recurse -Filter '*.java').FullName
javac -encoding UTF-8 -source 8 -target 8 -Xlint:-options -classpath $api -d "$work\classes" $sources "$work\gen\com\sonora\music\R.java"
if ($LASTEXITCODE -ne 0) { throw "javac failed" }
jar cf "$work\code.jar" -C "$work\classes" .
& "$tools\d8.bat" --min-api 24 --lib $api --output "$work\dex" "$work\code.jar"
jar uf "$work\unsigned.apk" -C "$work\dex" classes.dex
& "$tools\zipalign.exe" -f 4 "$work\unsigned.apk" "$work\aligned.apk"
& "$tools\apksigner.bat" sign --ks build\sonora-debug.keystore --ks-pass pass:android --out $out "$work\aligned.apk"
& "$tools\apksigner.bat" verify --verbose $out
& "$tools\zipalign.exe" -c 4 $out
& "$tools\aapt.exe" dump badging $out | Select-String 'package:|launchable-activity|sdkVersion'
