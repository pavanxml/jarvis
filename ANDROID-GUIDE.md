# JARVIS Lite 1.4.3

This is an Android test build for the existing Lite application. The full 1.4.2 installer was reported by the realme scanner. Do not reinstall it or disable security checks. Use [JARVIS in your browser](https://jarvis-pavanxml.netlify.app/) while the Android build is under review. If the phone reports another detection, stop and save the threat name and app version for [realme support](https://www.realme.com/in/support).

## What changed

- Microphone access starts with a user action. Tap the orb to speak once, or choose **Enable Hey Jarvis** and **While JARVIS is open**. The wake recognizer uses a local English model. The phone’s speech provider may use its network service for longer commands.
- Background listening is optional. It requires a visible notification with a stop control and pauses on a locked screen. Device battery management may interrupt listening. Check the notification to see when it is active.
- “No speech detected” means the speech recognizer timed out. Check microphone access, then speak when Listening appears. If JARVIS could not understand the words, check Voice language and try a short command.
- The build excludes contacts, phone answering, accessibility gestures, reel scrolling and the system keyboard. Music controls require a compatible active media player.
- The build contains no personal Gemini key. An optional key entered in the native dialog is kept in process memory until disconnected or the process ends.

## Build review

The [signed test APK](releases/JARVIS-Lite-1.4.3.apk) is packaged from `../outputs/JARVIS-Lite-1.4.3.apk`. Its [SHA-256 checksum](releases/SHA256SUMS) identifies this build. The package is `com.pavanxml.jarvisvoice.lite` with version code 8. It targets Android 16 and requires Android 8 or newer. It uses the existing Lite signing certificate. The installer’s signature and content checks do not predict the phone scanner’s verdict.

Before public release, verify installation and an update from Lite on an isolated Android test device. Check the first launch with microphone access denied, one-shot speech, wake opt-in and stop, the notification stop action, screen lock, call handling and app exit. Confirm the realme scanner verdict separately.
