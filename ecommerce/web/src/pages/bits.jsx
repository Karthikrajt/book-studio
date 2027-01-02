import { useEffect, useId, useRef, useState } from 'react';
import Icon from '../Icon.jsx';

/** The top of every page: the heading, and one sentence. The way back stands above it (Pages.jsx). */
export const Head = ({ title, children }) => (
  <div className="page-head">
    <h1 tabIndex={-1}>{title}</h1>
    {children && <p>{children}</p>}
  </div>
);

export function Field({ label, error, hint, as: Tag = 'input', children, ...rest }) {
  const id = useId();
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <Tag id={id} aria-invalid={error ? true : undefined} aria-describedby={error || hint ? `${id}-more` : undefined} {...rest}>{children}</Tag>
      {(error || hint) && <p id={`${id}-more`} className={error ? 'error' : 'hint'}>{error || hint}</p>}
    </div>
  );
}

export const Tick = ({ children, ...rest }) => <label className="tickbox"><input type="checkbox" {...rest} /><span>{children}</span></label>;

/** One choice out of a few, as toy blocks. "wide" is for long names and for choices with a picture. */
export const Pick = ({ legend, name, options, value, onChange, disabled, wide }) => (
  <fieldset className={wide ? 'pick wide' : 'pick'} disabled={disabled}>
    <legend>{legend}</legend>
    <div>
      {options.map(([id, label, more, look]) => (
        <label key={id}>
          <input type="radio" name={name} checked={value === id} onChange={() => onChange(id)} />
          <span>{look && <img src={look} alt="" />}<b>{label}</b>{more && <em>{more}</em>}</span>
        </label>
      ))}
    </div>
  </fieldset>
);

export const Empty = ({ title, as: Title = 'h1', children }) => <div className="empty"><img src="./pictures/friend-boy.webp" alt="" width="466" height="560" /><div><Title tabIndex={-1}>{title}</Title>{children}</div></div>;
export const Safe = ({ children }) => <p className="demo"><Icon name="lock" /><span>{children}</span></p>;
export const Wait = ({ children = 'One moment…' }) => <p className="loading" role="status">{children}</p>;
/** Says what the server refused. */
export const Problem = ({ error, children }) => error && <p className="error" role="alert">{error.message ?? error} {children}</p>;
/** Picks up an answer from the server: [data, error, load again]. */
export function useAnswer(ask, keys) {
  const [answer, setAnswer] = useState({});
  const [again, setAgain] = useState(0);
  useEffect(() => {
    let gone = false;
    ask().then(data => { if (!gone) setAnswer({ data }); }, error => { if (!gone) setAnswer(old => ({ ...old, error })); });
    return () => { gone = true; };
  }, [...keys, again]);
  return [answer.data, answer.error, () => setAgain(n => n + 1)];
}
/** A button that works until the server has answered, and can't be pressed twice. */
export function Do({ work, children, className = 'button', onError, ...rest }) {
  const [busy, setBusy] = useState(false);
  const here = useRef(true);
  useEffect(() => { here.current = true; return () => { here.current = false; }; }, []);
  const go = async () => {
    setBusy(true);
    onError?.(null);
    try { await work(); } catch (error) { onError?.(error); }
    if (here.current) setBusy(false);
  };
  return <button type="button" className={className} disabled={busy} aria-busy={busy} onClick={go} {...rest}>{children}</button>;
}
export const Stars = ({ n }) => <span className="stars" role="img" aria-label={`${n} of 5 stars`}>{'★'.repeat(Math.round(n))}<i>{'★'.repeat(5 - Math.round(n))}</i></span>;
export const Heart = ({ p, wishes, onWish }) => p.productId && (
  <button className="heart" aria-pressed={wishes.includes(p.productId)} aria-label={`${wishes.includes(p.productId) ? 'Take off' : 'Put on'} my wish list: ${p.name}`} onClick={() => onWish(p.productId)}><Icon name="heart" /></button>
);
export const day = at => new Date(at).toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric' });
/** Moves the keyboard and the eye to the first field with a mistake. */
export const toMistake = form => requestAnimationFrame(() => {
  form.querySelector('.error')?.scrollIntoView({ block: 'center' });
  form.querySelector('[aria-invalid]')?.focus({ preventScroll: true });
});
