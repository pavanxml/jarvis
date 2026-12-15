# JARVIS 1.4.2 for Android

Download the full APK from [JARVIS](https://jarvis-pavanxml.netlify.app/) and open it from Downloads on Android 8 or newer. The full build updates earlier releases signed with the same certificate. Keep any existing app data in place.

If Android says “App not installed”, check free storage and download a fresh copy. [JARVIS Lite](https://jarvis-pavanxml.netlify.app/JARVIS-Lite-1.4.2.apk) is a smaller, separate app. Tap **Speak now** to use the phone’s speech recognition service while Lite is open. Lite has its own settings and notes. Hands-free wake, background listening, phone commands, reel controls and the voice keyboard need the full build. If the device blocks an installation, keep its protections enabled and check the specific installer message.

The instructions below refer to the full app.

**Personal build** — Gemini starts automatically. Say “Hey Jarvis, ask Gemini why the sky is blue.” General questions are sent to Google as text, even in background mode. Switch Gemini off in Settings to stop new requests. This choice survives restarting the app. The personal APK contains a recoverable key even when Gemini is off. Keep it private and revoke the key in Google AI Studio if you lose the file.

## Start here

1. In JARVIS, choose **Settings → Spoken replies** and make sure sound is on.
2. Select **Background listening → Start with notification**. Allow microphone and notification access if prompted. Leave the app in Recents.
3. Wait for the listening notification. Keep your phone unlocked and say **Hey Jarvis, what time is it?** For longer questions say **Hey Jarvis**, wait for the tone and speak.
4. Say **Hey Jarvis, stop** or use **Stop** in the notification to turn off listening. Locking the screen pauses the microphone. Background listening also pauses during calls and while the JARVIS keyboard is active.

The wake phrase is processed locally. Your Android speech provider may process the next request online. People or videos nearby can trigger commands. Android may suspend the service. Opening other apps from the background can require a notification tap.

## Reels and music

Select **Settings → Reel controls → Open Accessibility settings**. Enable **JARVIS reel controls** only if you want this feature. Android may restrict this permission. Turn the service off on the same screen to revoke access.

Open a vertical video in Instagram, Instagram Lite, YouTube, Facebook or TikTok, in portrait and full screen. Say **Hey Jarvis, move that reel** or **Hey Jarvis, previous reel**. JARVIS checks the foreground app name and sends one swipe. It cannot see which screen you are on, so a regular feed in those apps may scroll too. If the app is not recognized, reopen the video.

Start a playlist in a player that supports media keys. Say **Hey Jarvis, change the song**, **previous track**, **pause music** or **resume music**. The player decides whether it can skip. Named songs, radio stations and podcasts go to a compatible music app or search page.

## Optional connections

- **Standard build only** — **Settings → Gemini · Connect** opens a private Android dialog. Enter a fresh key for your own Google AI Studio project. Disconnect in the same menu. The key stays in the running app process and is lost when that process ends. Never share a key in chat or put one in a build. Keep billing disabled for free usage. See [Google AI Studio](https://aistudio.google.com/api-keys), [pricing](https://ai.google.dev/gemini-api/docs/pricing) and [data terms](https://ai.google.dev/gemini-api/terms). General questions go to Google as text when enabled, including in background mode. Avoid personal details. Gemini replies are displayed and spoken. They cannot trigger commands.
- **Settings → Online answers** enables named-city forecasts from [Open-Meteo](https://open-meteo.com/) using [GeoNames](https://www.geonames.org/) and topic summaries from [Wikipedia](https://en.wikipedia.org/) under [CC BY-SA](https://creativecommons.org/licenses/by-sa/4.0/). Try **Weather in Chennai tomorrow** or **What is gravity?** No GPS access is required. A connected Gemini session takes priority over Wikipedia for general questions.
- **Settings → Home Assistant** accepts your own HTTPS server origin, a dedicated non-admin token and one entity each for light, fan, climate and media player. JARVIS encrypts these settings on the phone. Only on and off commands for the configured entities are supported. Make sure everyone nearby can safely operate these devices. Disconnect in the same menu and revoke the token on the server when no longer needed. **Show my cameras** opens the separate Home Assistant app. Select the camera there.
- **Voice answering** is optional. Incoming cellular calls require the exact answer command and Android support. You speak to the caller. Outgoing calls and messages require review.

## Try these commands

Start each line with **Hey Jarvis**. More examples are in **Settings → Command guide**.

| Say | What happens |
| --- | --- |
| Show my dashboard | Shows today's date, time, battery, list count and connections in the app. In the background you hear the briefing. |
| Good morning | Reads the time, date, battery and shopping list count. |
| Set an alarm for seven AM | Hands off to your Clock app. |
| Remind me to stretch in ten minutes | Requests a labeled timer. Check it in Clock. |
| Schedule a meeting called team sync tomorrow at three PM | Opens a one-hour event draft. Review and save it in Calendar. |
| Ask Gemini why the sky is blue | Requests a short answer when connected. |
| Show the latest news | Opens a search for news. |
| Traffic to Mumbai | Opens driving directions in Maps. |
| Add milk to my shopping list | Saves an item on this device. |
| Show my Amazon orders | Opens Amazon India order history. Sign in there. No orders are placed. |
| How do I make chai? | Reads a short recipe. Rice and oatmeal work offline too. Other recipes open a search. |
| Convert two cups to milliliters | Uses a 240 ml cup. |
| Calculate twenty five times eight | Answers a simple calculation. |
| Quiz me | Starts a family maths question. Say “Hey Jarvis, my answer is eight” within 90 seconds. |
| Tell me a joke | Reads a joke. Also try a bedtime story, coin flip or dice roll. |
| Repeat that | Repeats a recent supported answer in the same listening mode for up to 90 seconds. |
| Turn on the light | Asks your configured Home Assistant server to switch on the light. |
| Start my study routine | Requests a playback pause and reads your latest note aloud. |
| Good night | Requests a playback pause and reads your battery status. |

JARVIS is independent of Amazon. It does not run Alexa Skills, manage family accounts, monitor cameras, place orders or implement Echo hardware features. Home devices, calls and playback depend on your apps, accounts and phone. Confirm each with a non-sensitive example before relying on it.
