/**
 * Cell and player colours. Each is a theme variable (--c-…, set in src/themes/) with the original colour as
 * fallback, so every theme can tone them to fit (muted on felt, bright in the arcade, pastel on paper).
 */
export enum ColorEnum {
  Blue = 'var(--c-blue, #2e99fa)',
  Gray = 'var(--c-gray, #d5d4d4)',
  Green = 'var(--c-green, #a2d752)',
  Yellow = 'var(--c-yellow, #ffd753)',
  Red = 'var(--c-red, #ff9696)',
  Orange = 'var(--c-orange, #ffb347)',

  Pink = 'var(--c-pink, #FFB3BA)',
  Peach = 'var(--c-peach, #FFDFBA)',
  LightYellow = 'var(--c-light-yellow, #FFFFBA)',
  Mint = 'var(--c-mint, #baffc0)',
  Sky = 'var(--c-sky, #BAE1FF)',
  Lavender = 'var(--c-lavender, #E6CCFF)',
  PastelPurple = 'var(--c-pastel-purple, #F0D9FF)',
  SoftGreen = 'var(--c-soft-green, #D9EAD3)',
  LightGold = 'var(--c-light-gold, #FFF2CC)',
  BabyBlue = 'var(--c-baby-blue, #CFE2F3)',

  DarkBlue = 'var(--c-dark-blue, #002e5b)',
  DarkGray = 'var(--c-dark-gray, #3e3e3e)',
  DarkGreen = 'var(--c-dark-green, #2e4a00)',
  DarkYellow = 'var(--c-dark-yellow, #614a01)',
  DarkRed = 'var(--c-dark-red, #6a0000)',
  DarkOrange = 'var(--c-dark-orange, #cc5500)',

  DarkPink = 'var(--c-dark-pink, #800000)',
  DarkPeach = 'var(--c-dark-peach, #7F4F24)',
  DarkLightYellow = 'var(--c-dark-light-yellow, #665c00)',
  DarkMint = 'var(--c-dark-mint, #006644)',
  DarkSky = 'var(--c-dark-sky, #003366)',
  DarkLavender = 'var(--c-dark-lavender, #4B0082)',
  DarkPastelPurple = 'var(--c-dark-pastel-purple, #5D3A9B)',
  DarkSoftGreen = 'var(--c-dark-soft-green, #274E13)',
  DarkLightGold = 'var(--c-dark-light-gold, #7F6000)',
  DarkBabyBlue = 'var(--c-dark-baby-blue, #134F5C)',
}

export const playersColors: { background: ColorEnum; color: ColorEnum }[] = [
  {background: ColorEnum.Peach, color: ColorEnum.DarkPeach},
  {background: ColorEnum.Sky, color: ColorEnum.DarkSky},
  {background: ColorEnum.PastelPurple, color: ColorEnum.DarkPastelPurple},
  {background: ColorEnum.Mint, color: ColorEnum.DarkMint},
  {background: ColorEnum.LightYellow, color: ColorEnum.DarkLightYellow},
  {background: ColorEnum.BabyBlue, color: ColorEnum.DarkBabyBlue},
  {background: ColorEnum.LightGold, color: ColorEnum.DarkLightGold},
  {background: ColorEnum.SoftGreen, color: ColorEnum.DarkSoftGreen},
  {background: ColorEnum.Lavender, color: ColorEnum.DarkLavender},
  {background: ColorEnum.Pink, color: ColorEnum.DarkPink},
];
