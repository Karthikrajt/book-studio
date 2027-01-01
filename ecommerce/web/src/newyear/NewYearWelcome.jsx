import Icon from '../Icon.jsx';
import NewYearFilm, { FILM_YEAR } from './NewYearFilm.jsx';
import { split } from './rules.js';

/** The words after midnight. */
export default function NewYearWelcome({ season, only }) {
  const [before, year, after] = split(season.heading, season.year);
  return (
    <>
      <h1 className="ny-title happy" tabIndex={-1}><span>{before}</span>{year && <> <b>{year}{after}</b></>}</h1>
      <div className="ny-welcome">{season.text.split('\n').filter(Boolean).map(line => <p key={line}>{line}</p>)}</div>
      {!only && <a className="button ny-go" href="#shop">Explore gift shop<Icon name="arrow" /></a>}
      {only && season.year === FILM_YEAR && <NewYearFilm />}
    </>
  );
}
