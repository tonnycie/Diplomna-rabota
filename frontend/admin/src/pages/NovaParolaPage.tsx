import { zadaiNovaParola } from '../api/auth';
import { ZadavaneNaParola } from '../auth/ZadavaneNaParola';

/** Екранът, на който води връзката от писмото „Нова парола за Перо“. */
export function NovaParolaPage() {
  return (
    <ZadavaneNaParola
      lead="Избери нова парола"
      butonTekst="Запиши паролата"
      zapishi={zadaiNovaParola}
      nevalidnaVrazka="Връзката за нова парола вече не важи — важи един час и само веднъж. Поискай нова от „Забравена парола“."
    />
  );
}
