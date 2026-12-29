import { useEffect, useRef, useState } from 'react';
import { put } from '../api.js';
import { FRIENDS } from '../newyear/rules.js';
import { Card, Chips, Form, Head, Load, Tag, time } from './kit.jsx';

const ZONES = ['Asia/Kolkata', 'Asia/Dubai', 'Asia/Singapore', 'Australia/Sydney', 'Europe/London', 'America/New_York', 'America/Los_Angeles', 'Etc/UTC'];
const FIELDS = [
  ['p1', 'When', { type: 'part' }],
  ['enabled', 'Show the New Year in the shop', { type: 'tick' }], ['previewOnly', 'Preview mode: only the team sees it', { type: 'tick', hint: 'Visitors see the usual shop, and no countdown, until you take this tick out.' }],
  ['onlyCountdown', 'Keep the shop closed: visitors see only this page', { type: 'tick', hint: 'The countdown, then the New Year wish, and nothing else. Take this tick out on the day you open the shop. Whoever is signed in here always sees the whole shop.' }],
  ['start', 'The countdown starts', { type: 'datetime-local', required: true }], ['target', 'The New Year begins', { type: 'datetime-local', required: true }],
  ['timeZone', 'Time zone of both', { type: 'select', options: ZONES.map(z => [z, z === 'Asia/Kolkata' ? 'India (IST)' : z.split('/')[1].replace('_', ' ')]) }], ['celebrationHours', 'The celebration lasts (hours)', { type: 'number', step: 1, min: 1, required: true, hint: 'Then the shop’s blue doors come back by themselves.' }],
  ['p2', 'Words', { type: 'part' }],
  ['countdownHeading', 'Heading of the countdown', { required: true, maxLength: 80, wide: true }], ['announcement', 'News under the clock (optional)', { maxLength: 160, wide: true }],
  ['heading', 'Heading of the celebration', { required: true, maxLength: 60, wide: true, hint: 'The year in it is written large and in gold.' }], ['text', 'Text of the celebration', { type: 'textarea', rows: 3, maxLength: 240 }],
  ['p3', 'Scene', { type: 'part' }],
  ['characters', 'Who celebrates', { type: 'many', options: Object.entries(FRIENDS).map(([id, f]) => [id, f[4]]) }],
  ['fireworks', 'Fireworks', { type: 'tick' }], ['confetti', 'Confetti after midnight', { type: 'tick' }], ['backgroundMoves', 'Clouds, stars and lights move', { type: 'tick' }], ['charactersMove', 'The characters wave and hop', { type: 'tick' }],
  ['matchTheme', 'Take the colours of the shop', { type: 'tick', hint: 'Off: violet and gold.' }],
  ['p4', 'Where', { type: 'part' }],
  ['onComputers', 'On computers and wide tablets', { type: 'tick' }], ['onPhones', 'On phones and small tablets', { type: 'tick' }],
];
const PLAYS = [['', 'Countdown'], ['last', 'Last ten seconds'], ['party', 'Celebration']];
const SCREENS = { phone: ['Phone', 390, 760], computer: ['Computer', 1280, 760] };

/** The real shop front in a frame, with what the form says now, saved or not. */
function Preview({ value }) {
  const frame = useRef(null);
  const box = useRef(null);
  const [play, setPlay] = useState('');
  const [round, setRound] = useState(0); // pressing the same button again starts it again
  const [screen, setScreen] = useState(() => (window.innerWidth < 1024 ? 'phone' : 'computer'));
  const [scale, setScale] = useState(0.5);
  const [, wide, tall] = SCREENS[screen];
  const send = () => frame.current?.contentWindow.postMessage({ newYear: value, play }, window.location.origin);
  const latest = useRef(send);
  latest.current = send;
  useEffect(() => {
    const hear = e => { if (e.origin === window.location.origin && e.source === frame.current?.contentWindow && e.data === 'new-year-ready') latest.current(); };
    window.addEventListener('message', hear);
    return () => window.removeEventListener('message', hear);
  }, []);
  useEffect(() => { const wait = setTimeout(() => latest.current(), 250); return () => clearTimeout(wait); }, [value, play, round]);
  useEffect(() => {
    const fit = new ResizeObserver(([e]) => setScale(Math.min(1, e.contentRect.width / wide)));
    fit.observe(box.current);
    return () => fit.disconnect();
  }, [wide]);
  return (
    <section className="view" aria-label="Preview">
      <h3>Preview</h3>
      <p className="hint">The real shop with what you chose here, before you save. Visitors don’t see it.</p>
      <Chips label="Moment" options={PLAYS} value={play} onChange={id => { setPlay(id); setRound(round + 1); }} />
      <Chips label="Screen" options={Object.entries(SCREENS).map(([id, s]) => [id, s[0]])} value={screen} onChange={setScreen} />
      <div className="shop-view" ref={box} style={{ height: tall * scale, maxWidth: wide }}>
        <iframe ref={frame} title="Preview of the shop" src="../?new-year-preview" style={{ width: wide, height: tall, transform: `scale(${scale})` }} />
      </div>
      <p><a href={`../?new-year-preview=${play}`} target="_blank" rel="noreferrer">Open the saved one in its own tab</a></p>
    </section>
  );
}

const stateOf = s => {
  if (s.onlyCountdown) return ['Active', 'Visitors see only the New Year page'];
  if (!s.enabled) return ['x', 'Switched off'];
  if (new Date(s.endsAt) <= new Date()) return ['x', 'Over'];
  if (s.previewOnly) return ['Waiting', 'Only the team sees it'];
  if (new Date(s.startsAt) > new Date()) return ['Waiting', 'Starts by itself'];
  if (new Date(s.targetAt) <= new Date()) return ['Active', 'Celebrating now'];
  return ['Active', 'Counting down now'];
};

export default function NewYear() {
  return (
    <Load path="/admin/new-year">{(saved, reload) => (
      <>
        <Head title="New Year" tag={<Tag of={stateOf(saved)[0]}>{stateOf(saved)[1]}</Tag>} />
        <p className="hint">{saved.onlyCountdown ? 'The shop is closed. Visitors see only the countdown and, from midnight, the New Year wish, until you take the tick out below. ' : 'It changes only the first screen of the shop and a line on the other pages. '}This admin portal works as always. In India the New Year begins {time(saved.targetAt)}{saved.onlyCountdown ? '' : <> and the celebration ends {time(saved.endsAt)}</>}.</p>
        <Card title="What the shop shows" className="with-view">
          <Form fields={FIELDS} start={saved} onSave={v => put('/admin/new-year', { ...v, celebrationHours: Math.round(v.celebrationHours ?? 0) })} onDone={reload}>{v => <Preview value={v} />}</Form>
        </Card>
      </>
    )}</Load>
  );
}
