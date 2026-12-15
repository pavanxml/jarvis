# JARVIS

[Open the browser app](https://jarvis-pavanxml.netlify.app/) · [Android test notes](ANDROID-GUIDE.md)

## Android release status

The full JARVIS 1.4.2 APK received a virus warning from the realme security scanner. The exact detection is unknown. Keep device protection enabled and discard that download. Both Android downloads were withdrawn from the website during review. Avoid APKs from older snapshots.

JARVIS Lite 1.4.3 is a **local test build**. Its installer and microphone behavior still need device testing. The live site offers the browser app only.

## Voice controls

Choose **Enable Hey Jarvis** and allow microphone access to listen for a wake phrase. Once the app says it is waiting, try “Hey Jarvis, open YouTube” or “Hey Jarvis, what time is it?” Use the orb for one command. Choose **Stop listening** to switch off voice activation.

In a browser, links open in a new tab if the browser allows it. Listening normally pauses when you switch tabs. **Listen across tabs** keeps listening where supported. The browser may still suspend background tabs and may send audio to its speech service. Notes and shopping lists are saved on the current device.

## Development

Run `node tests/serve.cjs` to preview the web app. Run `node --test tests/test.cjs tests/flow.cjs` for parser, interface, speech-state and offline asset tests. Speech recognition and native interfaces are simulated in these tests.

Run `./package-web.ps1` using PowerShell 7 to create a browser-only archive in `../outputs/JARVIS-web-1.4.3.zip`. Keep the verification tag, sitemap and robots file. Update the service worker cache version whenever the browser shell changes. The `legacy-redirect` directory belongs to the previous Netlify address.

Run `./android/build.ps1 -Lite` with JDK 21, Android SDK platform 36, build tools 36.0.0 and the local release signing identity. Run `./tests/verify-android.ps1` using PowerShell 7.4 or later to inspect the final signed file. The build pins the SHA-256 digests of the speech model and Maven archives and checks their extracted libraries.

Run the Java parser checks from the project directory.

```powershell
javac -encoding UTF-8 -d checks android/SpokenName.java android/DeviceRequest.java android/AssistantSkills.java android/PhoneRequest.java tests/NameChecks.java tests/MobileChecks.java
java -cp checks com.pavanxml.jarvisvoice.NameChecks
java -cp checks com.pavanxml.jarvisvoice.MobileChecks
```

For Android instrumentation, generate the synthetic clips with `tests/media-voices.ps1` and build the separate test APK with `tests/android/build-qa.ps1`. Use a disposable emulator with default security settings. Run `adb -e shell am instrument -w com.pavanxml.jarvisvoice.qa/com.pavanxml.jarvisvoice.AssistantChecks` with the Lite and test packages installed.

## Components

The Android build uses [Vosk Android 0.3.75](https://github.com/alphacep/vosk-api), the [Vosk small English US model 0.15](https://alphacephei.com/vosk/models) and [JNA 5.18.1](https://github.com/java-native-access/jna). Manrope is distributed with its [license](public/Manrope-LICENSE.txt).
