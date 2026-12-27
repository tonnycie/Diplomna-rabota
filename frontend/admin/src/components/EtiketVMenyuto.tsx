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
export function EtiketVMenyuto({ item }: { item: NavItem }) {
  if (!item.icon) {
    return <>{item.label}</>;
  }

  return (
    <span className="shell__etiket">
      <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
        stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
        <path d={OCHERTANIYA[item.icon]} />
      </svg>

      {item.label}
    </span>
  );
}
