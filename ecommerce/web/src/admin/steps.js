// What an order needs next. The server decides what is possible (o.next, p.steps, p.say); this only chooses what stands first.
/** What happened to a parcel or an order, as the button says it. */
export const HAPPENED = {
  Processing: 'I’m getting it ready', Packed: 'It is packed', Shipped: 'It was sent', OutForDelivery: 'It arrives today', DeliveryFailed: 'It couldn’t be delivered', Delivered: 'It was delivered',
  RtoInitiated: 'It is coming back undelivered', RtoDelivered: 'It came back undelivered', ReturnInTransit: 'It is on its way back', Returned: 'It is back with us',
};
const OVER = ['Delivered', 'Returned', 'RtoDelivered', 'Cancelled'];
const AWAY = ['Shipped', 'InTransit', 'OutForDelivery', 'DeliveryFailed', 'RtoInitiated'];

/** The everyday step of a parcel: one of p.steps or p.say, or null when there is none. */
export function parcelNext(p) {
  const has = step => p.steps.includes(step);
  const waits = ['AwbGenerated', 'PickupScheduled'].includes(p.status);
  if (has('send')) return 'send';
  if (has('awb')) return 'awb';
  if (waits && has('label') && !p.labelUrl) return 'label';
  if (has('pickup')) return 'pickup';
  if (has('manifest') && !p.manifestUrl) return 'manifest';
  const usual = p.isReturn ? ['ReturnInTransit', 'Returned'] : p.status === 'RtoInitiated' ? ['RtoDelivered'] : ['Shipped', 'Delivered'];
  return usual.find(s => p.say.includes(s)) ?? (has('track') ? 'track' : null);
}

const where = p => {
  const courier = p.courierName || p.providerName;
  return {
    Pending: 'The courier hasn’t taken the order yet', PickupScheduled: `Waiting for ${courier} to fetch it`, OutForDelivery: `Arrives today with ${courier}`,
    DeliveryFailed: `${courier} couldn’t deliver it`, RtoInitiated: 'Coming back undelivered',
  }[p.status] ?? (AWAY.includes(p.status) ? `On its way with ${courier}` : `Packed for ${courier}`);
};
/** Pieces that are in no parcel yet. */
export function unpacked(o) {
  const out = o.parcels.filter(p => !p.isReturn && p.status !== 'Cancelled').flatMap(p => p.items);
  return o.items.filter(i => !i.isDigital).reduce((n, i) => n + Math.max(0, i.quantity - out.filter(x => x.orderItemId === i.id).reduce((k, x) => k + x.quantity, 0)), 0);
}

/** Where an order is, and its one next step: { title, text, main, parcel }. main: 'new' (a parcel), 'return', 'refund', or a status to move the order to. Null: nothing is left to do. */
export function orderNext(o) {
  const open = o.parcels.filter(p => !p.isReturn && !OVER.includes(p.status));
  const move = o.next.find(s => s !== 'Processing');
  const with_ = parcel => ({ title: where(parcel), text: parcel.lastError, parcel });
  switch (o.status) {
    case 'PendingPayment': return { title: 'Waiting for payment', text: 'Nothing to do yet. When the buyer pays, we tell you.' };
    case 'Confirmed': case 'Processing': case 'Packed': {
      if (!o.needsDelivery) return { title: 'Paid', text: 'Only files, so there is no parcel.', main: o.next.includes('Delivered') ? 'Delivered' : undefined };
      const here = open.find(p => !AWAY.includes(p.status));
      if (here) return with_(here);
      const left = unpacked(o);
      if (left > 0) return { title: o.parcels.some(p => !p.isReturn && p.status !== 'Cancelled') ? `${left} ${left === 1 ? 'piece is' : 'pieces are'} still to pack` : 'Ready to pack', text: 'Pack it, then make the parcel here.', main: 'new' };
      return open[0] ? with_(open[0]) : { title: 'Packed', main: move };
    }
    case 'Shipped': return open[0] ? with_(open[0]) : { title: 'Sent', text: 'No parcel is open.', main: o.next.includes('Delivered') ? 'Delivered' : undefined };
    case 'ReturnRequested': {
      const r = o.returns.find(x => x.status === 'Requested') ?? o.returns.find(x => x.status === 'Approved');
      return r ? { title: r.status === 'Requested' ? 'The buyer wants to return something' : 'Waiting for the goods to come back', text: `“${r.reason}”`, main: 'return', back: r } : null;
    }
    case 'Returned': return o.refundable > 0 ? { title: 'The goods are back', text: 'You can send the money back now.', main: 'refund' } : null;
    default: return null;
  }
}
