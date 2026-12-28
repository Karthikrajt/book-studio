// Shows the notifications of the shop’s admin, also while it is closed (specs/049-notifications). It keeps no copy of any page.
self.addEventListener('push', event => {
  const { title, body, url, tag } = event.data?.json() ?? {};
  event.waitUntil(self.registration.showNotification(title ?? 'Shop admin', { body, tag, data: { url }, icon: '/admin/app-192.png' }));
});

self.addEventListener('notificationclick', event => {
  event.notification.close();
  const url = new URL(event.notification.data?.url ?? '/admin/', self.location.origin).href;
  event.waitUntil((async () => {
    // A window that already shows the page comes to the front; anything typed in other windows stays.
    const open = (await self.clients.matchAll({ type: 'window', includeUncontrolled: true })).find(w => w.url === url);
    await (open ? open.focus() : self.clients.openWindow(url));
  })());
});
