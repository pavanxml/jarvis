# JARVIS

[Open the browser app](https://jarvis-pavanxml.netlify.app/) · [Android test notes](ANDROID-GUIDE.md)

## Windows desktop

[Download JARVIS for Windows x64](releases/JARVIS-Windows.exe) · [SHA-256 checksums](releases/SHA256SUMS)

The unsigned EXE runs basic commands with .NET Framework 4.8 and an English Windows speech recognizer. Local AI models and optional wake detectors require separate setup.

Choose **Code** to create, edit and run a single-file console program, or **Apps** to find installed desktop applications. Try “Hey Jarvis, write a Python program to add two numbers”. [Code Studio](windows/README.md#code-studio) uses local language tools. Review generated programs carefully before allowing them to run under your Windows account.

[Windows quick start and commands](windows/README.md)

The x64 app uses Windows speech and accessibility controls. It works independently of Chrome and the Android app. Enable **Hey Jarvis** once per session or press **Ctrl + Alt + J** for one command. **Ctrl + Alt + X** stops listening, speech and pending actions. Use **Ask** for offline questions and **Guide me** for screen help with one-time approval.

Install JARVIS with its local AI files from this folder using `./windows/install.ps1`. Run `./windows/build.ps1 -Test` for voice and desktop checks, or add `-TestAI` to include on-device screen guidance. The test suite uses synthesized audio and its own temporary window. Leave that window in front until the checks finish.

## Android release status

The full JARVIS 1.4.2 APK received a virus warning from the realme security scanner. The exact detection is unknown. Keep device protection enabled and discard that download. Both Android downloads were withdrawn from the website during review. Avoid APKs from older snapshots.

[JARVIS Lite 1.4.3 for Android](releases/JARVIS-Lite-1.4.3.apk) is a **signed test build**. Its installer, microphone behavior and realme scanner verdict still need device testing. See the [Android test notes](ANDROID-GUIDE.md) before testing. The live site offers the browser app only.

## Voice controls

Choose **Enable Hey Jarvis** and allow microphone access to listen for a wake phrase. Once the app says it is waiting, try “Hey Jarvis, open YouTube” or “Hey Jarvis, what time is it?” Use the orb for one command. Choose **Stop listening** to switch off voice activation.

In a browser, links open in a new tab if the browser allows it. Listening normally pauses when you switch tabs. **Listen across tabs** keeps listening where supported. The browser may still suspend background tabs and may send audio to its speech service. Notes and shopping lists are saved on the current device.

## JARVIS in Chrome

JARVIS handles commands itself. A second chatbot, account or API key is unnecessary. Try “Hey Jarvis, calculate twenty five times eight”, “Convert ten kilometers to meters”, “What time is it in London?” or “Repeat that”. For other questions, JARVIS can use Chrome’s local language model if already available. If it cannot answer, you can choose a web search. A direct search command such as “Open YouTube and search for piano lessons” sends the requested search to that site.

In a regular browser, “Type” opens a local draft for you to review and copy. To control other tabs, run `node package-chrome.cjs` and load the **JARVIS-Chrome-1.0.3** folder inside `../outputs` in Chrome 116 or later using **Load unpacked** at `chrome://extensions`. To update an existing installation, keep its original folder, update the files there, click **Reload** on the JARVIS card and reopen the extension. No extra copy is needed.

1. Refresh [JARVIS](https://jarvis-pavanxml.netlify.app/) and click **Tab controls**. The installed extension opens its own JARVIS tab. Choose **Enable Hey Jarvis** and **Listen across tabs** if you want to give commands while looking at another page.
2. On the HTTPS page you want to control, select JARVIS in the Chrome toolbar. The **ON** badge identifies that page. It does not indicate microphone status. Look for **Waiting for “Hey Jarvis”** in JARVIS.
3. Start each request with “Hey Jarvis”. Try “What’s on this page?”, “Read this page”, “Keep reading”, “Read selected text”, “Scroll down” or “A little more”. “Again” repeats a recent scroll only. “Next tab” and “Previous tab” switch tabs without connecting JARVIS to the new page.
4. Say “Show numbers”, then “Point to number two” to highlight a control without activating it. “Click number two” activates a supported control or focuses the item for you. “Pause video” and “Resume video” work with a single accessible player in the main document.
5. Say “Focus Message and type Meet at five” for a uniquely labeled blank field, or “Type Meet at five” in an already focused field. Pause for about two seconds after dictating. “Change that to Meet at six” only works on JARVIS’s last unchanged draft in the same focused box for two minutes. Editing it yourself disables that correction. Review and send it yourself.
6. Say “Disconnect tab” or click the toolbar icon on the connected tab again. Say “Hey Jarvis, stop” to switch off listening.

Only the tab you select grants temporary access. The extension adds a launcher on the JARVIS homepage and keeps the selected tab and document IDs in session storage. It does not record the screen or feed page text to an AI. Reading uses the page’s headings and text, so images, canvas content and embedded frames may be unavailable. Dictated text is visible to the website even before submission. Avoid dictating passwords, codes and financial information.

## Development

Run `node tests/serve.cjs` to preview the web app. Run `node --test tests/test.cjs tests/flow.cjs` for parser, interface, speech-state and offline asset tests. Speech recognition and native interfaces are simulated in these tests.

Run `./package-web.ps1` using PowerShell 7 to create a browser-only archive in `../outputs/JARVIS-web-1.4.5.zip`. Keep the verification tag, sitemap and robots file. Update the service worker cache version whenever the browser shell changes. The `legacy-redirect` directory belongs to the previous Netlify address.

With Playwright Core and Chromium installed, run `node tests/companion.cjs` to exercise the extension in a temporary profile against a loopback test page. If needed, set `PLAYWRIGHT_CORE` to the installed module’s path. This test simulates recognized speech, speech output and the toolbar selection on a local test page. It exercises the actual packaged command logic without signing into an account or sending a message.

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
