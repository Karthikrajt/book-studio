/** True when the visitor asked for less motion or less data: the page then shows still pictures. */
export const wantsStills = () =>
  window.matchMedia('(prefers-reduced-motion: reduce)').matches ||
  window.matchMedia('(prefers-reduced-data: reduce)').matches ||
  navigator.connection?.saveData === true;

export const wide = () => window.matchMedia('(min-aspect-ratio: 1/1)');
