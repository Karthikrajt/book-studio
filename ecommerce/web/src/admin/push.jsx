import { useEffect, useState } from 'react';
import { post } from '../api.js';
import { Card, Do, Problem, Sure, useDesk } from './kit.jsx';

// Notifications on this phone or computer (specs/049-notifications). The browser keeps the subscription; push.js shows them.
const HOME = new URL('./', window.location.href).pathname;
const can = 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
const worker = () => navigator.serviceWorker.getRegistration(HOME);
const subscription = async () => (can ? (await worker())?.pushManager.getSubscription() : null);

/** Signing out also ends the notifications here: they show customers' names. */
export async function forgetDevice() {
  const mine = await subscription();
  if (!mine) return;
  await post('/admin/push/off', { endpoint: mine.endpoint });
  await mine.unsubscribe();
}

export function PushCard() {
  const { say } = useDesk();
  const [look, setLook] = useState(null);
  const [error, setError] = useState(null);
  const refresh = async () => { const endpoint = (await subscription())?.endpoint; setLook({ endpoint, blocked: can && Notification.permission === 'denied', ...(await post('/admin/push/look', { endpoint })) }); };
  useEffect(() => { refresh().catch(setError); }, []);
  const turnOn = async () => {
    setError(null);
    if (await Notification.requestPermission() === 'granted') {
      let made;
      try {
        await navigator.serviceWorker.register(`${HOME}push.js`);
        const ready = await navigator.serviceWorker.ready;
        await (await ready.pushManager.getSubscription())?.unsubscribe(); // It may belong to an older key of the server.
        made = (await ready.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: look.key })).toJSON();
      } catch { throw new Error('This device couldn’t be reached by its notification service. Check the internet and try again.'); }
      await post('/admin/push/on', { endpoint: made.endpoint, publicKey: made.keys.p256dh, authSecret: made.keys.auth });
      say('Notifications are on.');
    }
    await refresh();
  };
  const turnOff = async () => { setError(null); await forgetDevice(); say('Notifications are off on this device.'); await refresh(); };
  const allOff = async () => { setError(null); await post('/admin/push/off'); say('Notifications are off on all your devices.'); await refresh(); };
  return (
    <Card title="On this phone or computer">
      {!can ? <p>This browser can’t show notifications. On an iPhone, install the admin as an app first and open it from its icon.</p>
        : look?.blocked ? <p>Notifications are blocked for this site. Open the app’s or the browser’s settings on this device, allow notifications, and come back here.</p>
          : look?.here ? <>
            <p className="good">On. New orders, payments, returns, low stock and everything else in this list reach this device, also while the app is closed.</p>
            <div className="actions">
              <Do className="button" onError={setError} work={async () => { setError(null); await post('/admin/push/test', { endpoint: look.endpoint }); say('Sent. It should show in a few seconds.'); }}>Send a test</Do>
              <Do className="button line" onError={setError} work={turnOff}>Turn off here</Do>
            </div>
          </> : <>
            <p>Hear about new orders, payments, returns and low stock at once, also while the app is closed. Signing out turns it off again.</p>
            {look && <div><Do onError={setError} work={turnOn}>Turn on for this device</Do></div>}
          </>}
      {look?.others > 0 && <><p className="hint">Also on for {look.others} other {look.others === 1 ? 'device' : 'devices'} of yours.</p><div><Sure className="button line small" label="Turn off everywhere" text="Do this if you lost a phone. It turns notifications off on all your devices." work={allOff} /></div></>}
      <Problem error={error} />
    </Card>
  );
}
