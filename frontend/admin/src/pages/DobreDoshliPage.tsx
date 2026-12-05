import { priemiPokana } from '../api/auth';
import { ZadavaneNaParola } from '../auth/ZadavaneNaParola';

/** Екранът, на който води поканата за нов служител. */
export function DobreDoshliPage() {
  return (
    <ZadavaneNaParola
      lead="Добре дошъл в Перо. Избери си парола."
      butonTekst="Влез в панела"
      zapishi={priemiPokana}
      nevalidnaVrazka="Поканата вече не важи — важи седем дни и само веднъж. Поискай нова от администратора."
    />
  );
}
