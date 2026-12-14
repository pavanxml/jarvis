// Retire the old app shell. The next visit follows the permanent redirect.
// Keep local user data untouched and let open pages finish what they are doing.
self.addEventListener('install', event => event.waitUntil(self.skipWaiting()));
self.addEventListener('activate', event => event.waitUntil((async () => {
  await self.clients.claim();
  await self.registration.unregister();
})()));
