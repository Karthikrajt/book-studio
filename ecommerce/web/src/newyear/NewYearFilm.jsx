import { useRef, useState } from 'react';
import Icon from '../Icon.jsx';

// The film was made for one year. Another year on the admin page hides the button.
export const FILM_YEAR = 2027;

/** A button that plays the New Year film. Nothing of the film loads before someone presses it; on an upright screen they get the tall one. */
export default function NewYearFilm() {
  const box = useRef(null);
  const [film, setFilm] = useState(null);
  const play = () => {
    setFilm(window.matchMedia('(orientation: portrait)').matches ? 'tall' : 'wide');
    box.current.showModal();
  };
  return (
    <>
      <button className="button ny-play" onClick={play}><Icon name="play" />Watch our New Year video</button>
      <dialog ref={box} className="ny-film" data-film={film} aria-label="Our New Year video" onClose={() => setFilm(null)} onClick={e => { if (e.target === box.current) box.current.close(); }}>
        {film && <video src={`./film/new-year-${FILM_YEAR}-${film}.mp4`} width={film === 'tall' ? 720 : 1280} height={film === 'tall' ? 1280 : 720} controls autoPlay playsInline />}
        <button className="round close" aria-label="Close the video" onClick={() => box.current.close()}><Icon name="close" /></button>
      </dialog>
    </>
  );
}
