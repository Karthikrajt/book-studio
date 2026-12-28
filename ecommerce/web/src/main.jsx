import { createRoot, hydrateRoot } from 'react-dom/client';
import '@fontsource-variable/fredoka';
import '@fontsource-variable/nunito';
import './styles.css';
import App from './App.jsx';

// A product has its own address for search engines and shared links. The page itself uses the part after "#".
const product = window.location.pathname.match(/^\/product\/([^/]+)/);
if (product) window.history.replaceState(null, '', `/#/product/${product[1]}`);

const { shop, newYear } = document.documentElement.dataset; // set in the built pages (prerender.js)
const app = <App live={shop === 'live'} soon={shop === 'soon'} newYear={newYear} />;
// The built page already holds its first look (prerender.js); then the script only wakes it up, so nothing jumps.
const root = document.getElementById('root');
if (root.hasChildNodes()) hydrateRoot(root, app);
else createRoot(root).render(app);
