// Theme loader: importing this module registers every theme (beach lives in ../themes.js, the rest in this folder).
// To add a theme: create src/track/themes/<id>.js (it calls registerTheme from '../themes.js') and add ONE import line below.
// Consumers should import getTheme / themeIds from here (not from ../themes.js) so all themes are guaranteed to be registered.
export { registerTheme, getTheme, themeIds } from '../themes.js';
import './jungle.js';
import './night.js';
import './ice.js';
import './reef.js';
import './volcano.js';
