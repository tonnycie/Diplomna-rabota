/** „2026-12-31“ → „31.12.2026 г.“. Без `Date`: той е полунощ по UTC и на запад от нас сменя деня. */
export function denZaHora(data: string | null): string {
  return data ? `${data.split('-').reverse().join('.')} г.` : '';
}
