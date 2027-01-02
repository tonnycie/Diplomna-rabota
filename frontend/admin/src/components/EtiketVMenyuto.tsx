import { useChakashtiKomentari } from '../api/blog';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import type { NavIcon, NavItem } from '../navigation';

/* Само очертания, без запълване: `currentColor` взема цвета на записа, затова
   иконката се сменя заедно с надписа при посочване и при избор. */
export const OCHERTANIYA: Record<NavIcon, string> = {
  // Тяло с издатина отгоре и кръг за обектива.
  camera:
    'M9 5.5 7.4 8H4.5A1.5 1.5 0 0 0 3 9.5v8A1.5 1.5 0 0 0 4.5 19h15a1.5 1.5 0 0 0 1.5-1.5v-8'
    + 'A1.5 1.5 0 0 0 19.5 8h-2.9L15 5.5zM15.4 13.2a3.4 3.4 0 1 1-6.8 0 3.4 3.4 0 0 1 6.8 0z',
};

/**
 * Името на запис от менюто, с иконка вляво, ако има такава (Р185). Едно място
 * за обикновения запис, за групата и за децата ѝ: иначе иконка, дадена на
 * запис от друг вид, просто не се вижда.
 */
export function EtiketVMenyuto({ item, sgnata = false }: { item: NavItem; sgnata?: boolean }) {
  const broy = useBroyVMenyuto(item, sgnata);
  // Текстът за екранния четец е вътре: на `span` `aria-label` не се чете.
  const znachka = broy > 0 && (
    <span className="shell__broy">
      {broy}
      <span className="sr"> чакащи</span>
    </span>
  );

  if (!item.icon) {
    return znachka ? (
      <span className="shell__etiket">
        {item.label}
        {znachka}
      </span>
    ) : (
      <>{item.label}</>
    );
  }

  return (
    <span className="shell__etiket">
      <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
        stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
        <path d={OCHERTANIYA[item.icon]} />
      </svg>

      {item.label}
      {znachka}
    </span>
  );
}

/**
 * Броят до записа (6.3): чакащите коментари до „Коментари“, а при сгъната
 * група — до името ѝ. Чете се само от човек с право „съдържание“; без брояч в
 * записа заявка не тръгва.
 */
function useBroyVMenyuto(item: NavItem, sgnata: boolean): number {
  const { hasPolicy } = useAuth();
  const imaBroyach = item.broyach === 'komentari'
    || (sgnata && (item.children ?? []).some((dete) => dete.broyach === 'komentari'));
  const chakashti = useChakashtiKomentari(imaBroyach && hasPolicy(POLICIES.content));

  return imaBroyach ? (chakashti.data ?? 0) : 0;
}
