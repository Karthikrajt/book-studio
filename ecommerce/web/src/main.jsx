import { createRoot, hydrateRoot } from 'react-dom/client';
import '@fontsource-variable/fraunces/soft.css';
import '@fontsource-variable/catamaran';
import './styles.css';
import App from './App.jsx';

// The built page already holds its first look (prerender.js); then the script only wakes it up, so nothing jumps.
const root = document.getElementById('root');
if (root.hasChildNodes()) hydrateRoot(root, <App />);
else createRoot(root).render(<App />);
