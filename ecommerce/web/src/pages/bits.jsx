import { useId } from 'react';
import Icon from '../Icon.jsx';

/** The top of every page: the way back, the heading, and one sentence. */
export const Head = ({ title, children, trail = [] }) => (
  <div className="page-head">
    <nav aria-label="You are here"><a href="#/">Home</a>{trail.map(([name, to]) => <a key={to} href={to}>{name}</a>)}</nav>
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

/** One choice out of a few, as toy blocks. */
export const Pick = ({ legend, name, options, value, onChange, disabled }) => (
  <fieldset className="pick" disabled={disabled}>
    <legend>{legend}</legend>
    <div>
      {options.map(([id, label, more]) => (
        <label key={id}>
          <input type="radio" name={name} checked={value === id} onChange={() => onChange(id)} />
          <span><b>{label}</b>{more && <em>{more}</em>}</span>
        </label>
      ))}
    </div>
  </fieldset>
);

export const Empty = ({ title, as: Title = 'h1', children }) => <div className="empty"><img src="./pictures/friend-boy.webp" alt="" width="466" height="560" /><div><Title tabIndex={-1}>{title}</Title>{children}</div></div>;
export const Demo = ({ children }) => <p className="demo"><Icon name="lock" /><span>{children}</span></p>;
export const day = at => new Date(at).toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric' });
/** Moves the keyboard and the eye to the first field with a mistake. */
export const toMistake = form => requestAnimationFrame(() => {
  form.querySelector('.error')?.scrollIntoView({ block: 'center' });
  form.querySelector('[aria-invalid]')?.focus({ preventScroll: true });
});
