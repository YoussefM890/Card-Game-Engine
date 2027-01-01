/*
    v0.62: what a page says about what the server keeps, each where it happens and all of it on /what-we-keep.
    These lines must stay true: what is kept is decided in Services/Stats on the server (SavedChats, AnswerThumbs, MadeGames, StatsStore).
*/

/** Beside the chat with the AI, for as long as chats are saved (AppState.savesChats). */
export const CHAT_IS_SAVED = 'This chat is saved, with your thumbs and notes under its answers, only to test and fix the app and make the AI better. ' +
  'We don\'t save your name or your AI key, just the chat itself, so please don\'t write anything private in it.';

/** Where a game is saved and played. */
export const GAME_IS_SAVED = 'A game you make and play is saved on the server too, only to test and fix the app: its rules and its look, not your name and ' +
  'not your own pictures or sounds.';
