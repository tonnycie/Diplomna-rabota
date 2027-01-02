import { logoNaKurier } from '@shared/kurieri';

/**
 * Логото на куриера — официалният файл, без промяна на цвят и пропорции, на бял
 * фон (5.4). Без файл стои името: липсващото лого не бива да чупи екрана.
 */
export function LogoNaKurier({ kurier, golyamo = false }: { kurier: string; golyamo?: boolean }) {
  const adres = logoNaKurier(kurier);

  return adres === null ? (
    <span className={golyamo ? 'por-logo-ime por-logo-ime--golyamo' : 'por-logo-ime'}>{kurier}</span>
  ) : (
    <img className={golyamo ? 'por-logo por-logo--golyamo' : 'por-logo'} src={adres} alt={kurier} />
  );
}
