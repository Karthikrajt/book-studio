// When the New Year page shows what, with no screen, so the tests can check it alone. The server decides whether there is one
// (src/BookStudio.Core/Shop/NewYear.cs) and sends the moments and its own clock, because a visitor's clock may be wrong.

/** Everyone the scene can show: [picture, width, height, how far the next one stands to the right, name]. In the order they stand. */
export const FRIENDS = {
  brothers: ['brothers', 419, 590, 280, 'Dishu and Ruva'],
  grandpa: ['ny-grandpa', 310, 800, 390, 'Grandpa'],
  little: ['ny-little', 225, 330, 335, 'The little boy with the teddy'],
  grandma: ['ny-grandma', 302, 800, 225, 'Grandma'],
  girl: ['friend-girl', 266, 560, 145, 'Prithviksha'],
  boy: ['friend-boy', 358, 430, 358, 'Prithvik'],
};

/** What the settings start with, the same as on the server. */
export const DEFAULTS = {
  enabled: true, previewOnly: false, onlyCountdown: true, start: '2026-12-28T00:00', target: '2027-01-01T00:00', timeZone: 'Asia/Kolkata', celebrationHours: 72,
  countdownHeading: 'New Year 2027 is coming!', announcement: 'New joy, new smiles and new stories are on the way. Let’s count down together!',
  heading: 'Happy New Year 2027!', text: 'Wishing you and your family joy, good health and lots of smiles!\nMay 2027 be full of happy stories and new adventures.',
  characters: Object.keys(FRIENDS), fireworks: true, confetti: true, backgroundMoves: true, charactersMove: true, matchTheme: true, onComputers: true, onPhones: true,
};

/** The server's answer. skew: how far the visitor's clock is behind the server's, in milliseconds. */
export const fromServer = (s, now = Date.now()) => s && { ...s, start: Date.parse(s.startsAt), target: Date.parse(s.targetAt), end: Date.parse(s.endsAt), skew: Date.parse(s.now) - now };

/** While the shop is closed, the New Year page has no beginning and no end: the countdown, and from midnight on the wish. */
export const always = season => ({ ...season, start: 0, end: Infinity });

/** The moment a clock in this time zone shows this time: zoned('2027-01-01T00:00', 'Asia/Kolkata'). */
export function zoned(clock, timeZone) {
  const wanted = Date.parse(`${clock.slice(0, 16)}Z`);
  const shown = at => Date.parse(`${new Date(at).toLocaleString('sv-SE', { timeZone }).replace(' ', 'T')}Z`);
  const guess = wanted - (shown(wanted) - wanted);
  return guess - (shown(guess) - wanted); // the second step matters only around a change to summer time
}

/** What the team is trying out, before or without saving. play: "last" starts ten seconds before midnight, "party" just after it. */
export function fromAdmin(s, play, now = Date.now()) {
  const [start, target] = [zoned(s.start, s.timeZone), zoned(s.target, s.timeZone)];
  const end = target + s.celebrationHours * 36e5;
  const at = play === 'last' ? target - 10_900 : play === 'party' ? target + 1 : now >= start && now < target ? now : target - Math.min(target - start, 2 * 864e5 + 45296e3);
  return { ...s, start, target, end, year: Number(s.target.slice(0, 4)), skew: at - now };
}

export const phaseAt = (season, now) => (!season || now < season.start || now >= season.end ? 'off' : now < season.target ? 'countdown' : 'celebration');

/** The time left as days, hours, minutes and seconds. It says one second until the very moment, and never less than nothing. */
export function partsOf(ms) {
  const s = Math.max(0, Math.ceil(ms / 1000));
  return [Math.floor(s / 86400), Math.floor(s / 3600) % 24, Math.floor(s / 60) % 60, s % 60];
}

/** Splits "Happy New Year 2027!" so that the year can shine. */
export function split(heading, year) {
  const at = heading.indexOf(String(year));
  return at < 0 ? [heading, '', ''] : [heading.slice(0, at).trim(), String(year), heading.slice(at + 4).trim()];
}

/** Where everybody stands, for whoever was chosen: the middle of the group is the middle of the picture. */
export const WIDTH = 1733;
export const HEIGHT = 860;
export function places(characters) {
  const here = Object.keys(FRIENDS).filter(id => characters.includes(id));
  const last = here.at(-1);
  const wide = here.reduce((sum, id) => sum + FRIENDS[id][id === last ? 1 : 3], 0);
  let x = (WIDTH - wide) / 2;
  return here.map(id => { const [picture, w, h, step] = FRIENDS[id]; const at = { id, picture, left: x / WIDTH, width: w / WIDTH, height: h / HEIGHT }; x += step; return at; });
}
