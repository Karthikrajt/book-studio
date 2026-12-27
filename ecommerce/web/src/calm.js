/** True when the visitor asked for less motion: everything then stands still. */
export const isCalm = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;
