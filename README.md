# JARVIS

[Open JARVIS](https://jarvis-pavanxml.netlify.app/) · [Download the signed Android 1.4.2 APK](https://jarvis-pavanxml.netlify.app/JARVIS-1.4.2.apk)

The same [Android build](releases/JARVIS-1.4.2.apk) is included in this repository. It requires Android 8 or later.

**APK SHA-256** `7962a3f3fef3515634636e5c7d48855a1d4d8158fe270745c2f2970f720ab667`

[Download JARVIS Lite](https://jarvis-pavanxml.netlify.app/JARVIS-Lite-1.4.2.apk) for a separate tap-to-speak installation on Android 8+. Build with `./android/build.ps1 -Lite`. Lite omits the offline model, native libraries, background listening, phone services, reel controls and keyboard.

**Lite SHA-256** `f6775865aea068513446527f8ab8cc432d8b5a93660f46da36f2f61706f90228`

## Android 1.4.2

Run `./android/build.ps1` to create `../outputs/JARVIS-1.4.2.apk`. See the [Android setup and command guide](ANDROID-GUIDE.md).

The standard build always excludes personal credentials. Only the separate personal packager includes a Gemini key in an APK. Keep that APK private. Anyone with the file can extract the credential. It belongs outside version control, file sharing services and web releases.

## Use

**Install** offers the web app and the signed Android 1.4.2 download. In an already installed web app, use **Settings → Get JARVIS for Android**. Open the APK on an Android device to install or update it. Phone commands need the native app and the appropriate permissions. Notes and shopping lists are local to each browser or app and do not sync.

Select **Enable Hey Jarvis** once and allow the microphone when prompted. When the status reads **Waiting for “Hey Jarvis”**, say **Hey Jarvis, open YouTube** in one go or pause briefly after the wake phrase. App commands and app search are voice-only. You can also use the orb for a single spoken command.

Web links open in a new tab. If Chrome blocks the tab, select the pop-up blocked icon in the address bar, allow pop-ups for this site, and repeat the command. JARVIS stays open. By default, listening pauses when the page is hidden and resumes when it is visible again. Select **Listen across tabs → Enable across tabs** to allow the microphone to keep listening when using a different tab or app. This choice is saved on the device until you switch it off. Keep the JARVIS tab open. Browsers and phones may suspend a background tab. The microphone stays on while waiting on a visible page even if another window has focus. Your browser may send audio to its speech service. Say **Hey Jarvis, stop** or use **Stop listening** to disable voice activation.

- Say “What is the time?”, “What is today’s date?”, “Calculate 25 times 8” or “Open YouTube”.
- Say “WhatsApp to Sam saying I’m on my way”, review the draft, choose the chat in WhatsApp and send it there. Only full international numbers are used to address a chat directly.
- Use **Apps** to browse the list or add an HTTPS shortcut. Say “Hey Jarvis, find YouTube” to launch an app by name. General questions use the browser’s on-device model if it is already available. Otherwise choose a search link.
- Settings includes sound, voice language, shortcuts and examples. Voice input depends on the speech provider. Choose a supported language and check microphone access if voice input is unavailable.

## Android

The separate JARVIS APK supports Android 8+ with a current System WebView. It opens launcher apps exposed by Android and uses an offline Vosk wake detector. The first activation extracts the model locally. The subsequent command uses Android speech services and may require a connection. Select **Hey Jarvis → While JARVIS is open** for normal use. Say “Hey Jarvis, open YouTube” in one breath. The same direct command works with Chrome, WhatsApp and Google. For other apps, say “Hey Jarvis”, wait for the cue, then speak. Just saying “WhatsApp” opens it without a draft.

**Optional background mode** is under **Settings → Background listening**. Allow notifications and microphone access and start it while JARVIS is visible. A notification shows when enabled. While using other apps on an unlocked phone, say “Hey Jarvis, open YouTube” or say “Hey Jarvis”, wait for the beep and say the name of an installed launcher app. Tap the resulting notification to open the app. You can also ask the time or date. The background listener pauses when locked or when JARVIS Voice is visible. Stop with the notification’s Stop action, or say “Hey Jarvis” and then “stop”. It does not start itself at boot or survive removing JARVIS from Recents. Operating system power controls can stop the service. Supported timer and alarm commands open Android Clock. Your clock app may ask for confirmation.

### Android 1.4.2 voice commands

Start with **Hey Jarvis** on an unlocked phone. For a missed name, say just the wake phrase and speak the request after the cue. The first pass runs locally using an in-memory audio buffer. Android may send follow-up speech to its configured speech service. Anyone nearby can speak commands, so use voice answering only in a trusted setting.

- **Answer call** — Switch on **Settings → Voice answering → Allow voice answering** and grant Phone access. Enable background listening if the incoming call screen covers JARVIS. During an incoming mobile call, say “Hey Jarvis, answer call”. The assistant releases its microphone and you speak to the caller. Use Android’s Answer button if the system prevents voice answering. This feature does not handle WhatsApp or video calls.
- **Find contact Alex** or **Call Mom** — Allow Contacts on first use. Say an option number if there are several matches. Check the name and last four digits, then say “Yes, call” or “Cancel”. Allow phone calls when prompted or use the dialer. Calls use your mobile plan. Always use your phone dialer for emergency calls.
- **Text Alex saying See you soon** or **WhatsApp to Alex saying See you soon** — Review the recipient and send in the messaging app. Store an international number for best results. Contact matching takes place on your phone.
- **Set an alarm for seven AM**, **Set a five minute timer**, **Remind me to stretch in ten minutes** — Reminders use labeled timers or alarms. Check the time in Clock.
- **Add milk to my shopping list**, **Read my shopping list**, **Remove milk from my shopping list** — JARVIS saves up to 40 items locally.
- **Good morning** — Hear the date, time, battery level and number of items on the list. **Remember that I parked on level two** saves one note locally and replaces the previous one. **Read my last note** reads it aloud.
- **Volume up**, **Pause music**, **Next song**, **Open calendar**, **Open contacts** or **Open Bluetooth settings** use Android tools. **Weather in Chennai** uses optional online answers. **Latest news** opens a web search.

For voice typing in another app, open **Settings → Voice keyboard** in JARVIS. Allow microphone access, enable **JARVIS Voice** in Android Keyboard settings, then select that keyboard in the target chat. Turn on **Hey Jarvis** on the keyboard once. Say the phrase, wait for **Listening**, dictate, and tap **Insert**. Review and send in the target app. Use **Switch keyboard** to return to your usual keyboard. Voice typing is disabled in password fields, numeric fields and editors opting out of personalized learning. The keyboard does not read text from other apps. Android speech services must support speech input.

## Maintenance

The web root is `public`. Run `node tests/serve.cjs` from this folder to preview on the loopback address it prints. Run `node --test tests/test.cjs tests/flow.cjs` to verify the parser, voice state, offline assets and UI logic with simulated speech and native interfaces. Bump the service worker cache version when changing the shell.

Run `./package-web.ps1` in PowerShell 7 to package the web app and signed Android release into `../outputs/JARVIS-web-1.4.2.zip`. Upload that archive to the JARVIS Netlify project. The APK stays outside the web source directory so it cannot be bundled inside another APK. Keep the verification tag, robots.txt and sitemap.xml on the public site. The separate `legacy-redirect` folder is only for the previous Netlify address.

Android uses JDK 21, Android SDK 36 and Build Tools 36.0.0 on Windows. Run `./android/build.ps1` in PowerShell 7. The script obtains Vosk and JNA from Maven Central and the English speech model from Alpha Cephei. It signs using the local JARVIS key in the Windows profile's .android directory. Back up the private key and its DPAPI-protected password securely for future updates. Neither is included in the project or web build. To repeat the optional audio tests, extract android/deps/model.zip under checks and install vosk 0.3.45 with Python, then run tests/voices.ps1. This uses synthesized sample phrases, not a phone microphone.

Run the mobile logic checks from the project folder with JDK 21.

```powershell
javac -encoding UTF-8 -d checks android/SpokenName.java android/DeviceRequest.java android/AssistantSkills.java android/PhoneRequest.java tests/NameChecks.java tests/MobileChecks.java
java -cp checks com.pavanxml.jarvisvoice.NameChecks
java -cp checks com.pavanxml.jarvisvoice.MobileChecks
```

For a disposable Android emulator, generate speech samples with `powershell.exe -NoProfile -File tests/media-voices.ps1`. Run `./tests/android/build-qa.ps1` after the release build finishes. The test APK in `checks/test-apk` is separate from the app. Install both on an isolated emulator with default settings. Run `adb -e shell am instrument -w com.pavanxml.jarvisvoice.qa/com.pavanxml.jarvisvoice.AssistantChecks` to test native intents, Android media callbacks, simulated speech, gesture geometry and privacy defaults.

Before relying on voice answering, test an incoming call with another phone. Check that the permission is optional, the phone stays locked when locked, the speaker can be heard, and listening resumes after hang-up. Synthetic audio and parser tests cannot verify Android calling behavior.

The Android build uses Vosk Android 0.3.75, Vosk small English US model 0.15 and JNA 5.18.1 under Apache License 2.0. Sources are at https://github.com/alphacep/vosk-api, https://alphacephei.com/vosk/models and https://github.com/java-native-access/jna. Manrope is distributed with the license in public/Manrope-LICENSE.txt.
