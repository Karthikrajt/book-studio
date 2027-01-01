// The one dropdown of the admin: tap it, type a few letters, choose.
import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';

const MOST = 100;
const flat = text => String(text ?? '').toLowerCase().normalize('NFD').replace(/\p{M}/gu, '');

/** options: [[id, name]]; an id of '' means nothing chosen. free: any other text may be typed too, and the text itself is the value. pill: the small one above a list. */
export function Choose({ label, options, value, onChange, error, hint, free, pill, ...rest }) {
  const id = useId();
  const input = useRef(null);
  const list = useRef(null);
  const [open, setOpen] = useState(false);
  const [typed, setTyped] = useState(null); // null: nothing typed since it opened
  const [at, setAt] = useState(0);
  const now = String(value ?? '');
  const none = options.find(o => o[0] === '')?.[1];
  const chosen = free || now === '' ? now : options.find(o => String(o[0]) === now)?.[1] ?? now;
  const parts = flat(typed).split(/\s+/);
  const fits = typed ? options.filter(([, name]) => parts.every(p => flat(name).includes(p))) : options;
  const shown = fits.slice(0, MOST);
  const here = Math.min(at, shown.length - 1);

  const start = () => { if (open || rest.disabled) return; setAt(Math.max(0, options.findIndex(o => String(o[0]) === now))); setTyped(null); setOpen(true); };
  const stop = () => { setOpen(false); setTyped(null); };
  const choose = one => { onChange(one[0]); stop(); };
  // Leaving the field keeps what was typed when it is a name of the list, or when any text is fine.
  const leave = () => {
    const same = typed !== null && options.find(([, name]) => flat(name) === flat(typed).trim());
    if (same) onChange(same[0]); else if (typed !== null && free) onChange(typed.trim()); else if (typed === '' && none !== undefined) onChange('');
    stop();
  };
  const key = e => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); if (open) setAt(Math.max(0, Math.min(shown.length - 1, here + (e.key === 'ArrowDown' ? 1 : -1)))); else start(); }
    else if (e.key === 'Enter' && open) { e.preventDefault(); if (shown.length && !(free && typed)) choose(shown[here]); else leave(); }
    else if (e.key === 'Escape' && open) { e.preventDefault(); e.stopPropagation(); stop(); }
  };

  // The list lies above everything, also above a dialog, and stays clear of the phone's keyboard.
  useLayoutEffect(() => {
    if (!open) return undefined;
    const box = list.current;
    const put = () => {
      const [r, seen] = [input.current.getBoundingClientRect(), window.visualViewport];
      const [top, bottom] = [seen?.offsetTop ?? 0, (seen?.offsetTop ?? 0) + (seen?.height ?? innerHeight)];
      const [above, below] = [r.top - top - 10, bottom - r.bottom - 10];
      const up = below < 200 && above > below;
      const width = Math.min(Math.max(r.width, 230), document.documentElement.clientWidth - 16);
      Object.assign(box.style, { width: `${width}px`, left: `${Math.max(8, Math.min(r.left, document.documentElement.clientWidth - width - 8))}px`, maxHeight: `${Math.max(110, Math.min(320, up ? above : below))}px`, top: up ? 'auto' : `${r.bottom + 4}px`, bottom: up ? `${innerHeight - r.top + 4}px` : 'auto' });
    };
    box.showPopover?.();
    put();
    window.addEventListener('scroll', put, true);
    window.addEventListener('resize', put);
    window.visualViewport?.addEventListener('resize', put);
    window.visualViewport?.addEventListener('scroll', put);
    return () => { window.removeEventListener('scroll', put, true); window.removeEventListener('resize', put); window.visualViewport?.removeEventListener('resize', put); window.visualViewport?.removeEventListener('scroll', put); };
  }, [open]);
  useEffect(() => { if (open) list.current?.querySelector('[aria-selected=true]')?.scrollIntoView({ block: 'nearest' }); }, [open, here, typed]);

  const more = error || hint;
  return (
    <div className={pill ? `pill${now ? ' on' : ''}` : 'field'}>
      <label htmlFor={id}>{label}</label>
      <input {...rest} id={id} ref={input} className="choose" role="combobox" autoComplete="off" autoCapitalize="none" spellCheck={false} aria-autocomplete="list" aria-expanded={open} aria-controls={open ? `${id}-list` : undefined} aria-activedescendant={open && shown.length ? `${id}-${here}` : undefined}
        aria-invalid={error ? true : undefined} aria-describedby={more ? `${id}-more` : undefined} placeholder={none ?? rest.placeholder} value={typed ?? chosen}
        onClick={e => { if (!open) e.target.select(); start(); }} onChange={e => { setTyped(e.target.value); setAt(0); setOpen(true); }} onKeyDown={key} onBlur={leave} />
      {open && (
        <ul id={`${id}-list`} ref={list} className="choices" role="listbox" aria-label="Choices" popover="manual" onMouseDown={e => e.preventDefault()}>
          {shown.map((o, i) => <li key={`${o[0]} ${i}`} id={`${id}-${i}`} role="option" aria-selected={i === here} className={String(o[0]) === now ? 'now' : undefined} onClick={() => choose(o)}>{o[1]}</li>)}
          {fits.length > MOST && <li role="presentation" className="note">{fits.length - MOST} more. Type a few letters.</li>}
          {shown.length === 0 && <li role="option" aria-selected="false" aria-disabled="true" className="note">{free ? (typed ? `Not in the list. “${typed}” is used as you typed it.` : 'Type it.') : 'Nothing fits.'}</li>}
        </ul>
      )}
      {more && <p id={`${id}-more`} className={error ? 'error' : 'hint'}>{more}</p>}
    </div>
  );
}
