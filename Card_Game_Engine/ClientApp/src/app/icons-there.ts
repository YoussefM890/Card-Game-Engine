const FONT = 'Material Icons', CLASS = 'icons-there';

/**
 * v0.62: an icon is a word ("style") that Google's icon font draws as a picture. On a first visit that file comes seconds after the
 * page, and the words would show ("sty"). So icons stay hidden (styles.scss) until the font is there. Without the font they stay
 * hidden: buttons with only an icon say what they do by their label.
 */
export function showIconsWhenThere(page: Document = document) {
  const fonts = page.fonts;
  const look = () => {
    if (![...fonts].some(f => f.family.replace(/["']/g, '') === FONT && f.status === 'loaded')) return;
    page.documentElement.classList.add(CLASS);
    fonts.removeEventListener('loadingdone', look);
  };
  fonts.addEventListener('loadingdone', look);
  // (asked for here: the page may not have drawn an icon yet)
  fonts.load(`24px "${FONT}"`).then(look, () => {});
  look();
}
