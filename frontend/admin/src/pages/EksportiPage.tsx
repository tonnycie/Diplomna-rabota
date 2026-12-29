import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';

import { kogaPalno, tarsiDnevnik } from '../api/audit';
import { imeNaInterval, imeNaVidFid, vzemiFidove } from '../api/fidove';
import { imeNaIztochnik, imeNaSastoyanieNaImport, vzemiImportite } from '../api/import';

import '../components/templates/FormPage.css';
import './EksportiPage.css';

/** Подробностите на експортен ред в одита, както сървърът ги пише. */
interface EksportenZapis {
  shablon?: string;
  format?: string;
  redove?: number;
  produkti?: number;
  fayl?: string;
}

/**
 * Общият изглед „Експорти“ (решение 14): всички фидове и минали/течащи
 * импорти и експорти на едно място — вид, статус, тече ли сега, последно и
 * следващо изпълнение. Данните идват от Feeds, ImportRuns и одитния дневник.
 */
export function EksportiPage() {
  const fidove = useQuery({
    queryKey: ['fidove'],
    queryFn: vzemiFidove,
    refetchInterval: 15000,
  });

  const importi = useQuery({
    queryKey: ['import', 'runove'],
    queryFn: vzemiImportite,

    // Течащ импорт се гледа на живо; без такъв стига рядкото опресняване.
    refetchInterval: (zapitvane) =>
      zapitvane.state.data?.some((red) => red.status === 'Running') ? 2000 : 15000,
  });

  const eksporti = useQuery({
    queryKey: ['eksporti', 'odit'],
    queryFn: () =>
      tarsiDnevnik({ search: '', action: 'product.exported', page: 1, pageSize: 20 }),
  });

  const eksportniRedove = useMemo(
    () =>
      (eksporti.data?.items ?? []).map((red) => {
        let danni: EksportenZapis = {};

        try {
          danni = red.changes ? (JSON.parse(red.changes) as EksportenZapis) : {};
        } catch {
          // Старите записи може да нямат четим JSON — редът остава без числа.
        }

        return { ...red, danni };
      }),
    [eksporti.data],
  );

  return (
    <div className="eksporti">
      <header className="eksporti__glava">
        <h1>Експорти</h1>
        <p className="forma__opisanie">
          Всички фидове и импорти на едно място. Самите настройки са в
          „Продукти“ → „Експортиране“ / „Импортиране“.
        </p>
      </header>

      <section className="eksporti__sekciya" aria-label="Динамични фидове">
        <h2>Динамични фидове</h2>

        {fidove.data?.length === 0 ? (
          <p className="forma__opisanie">Още няма фидове.</p>
        ) : (
          <table className="eksporti__tablica">
            <thead>
              <tr>
                <th scope="col">Фид</th>
                <th scope="col">Платформа</th>
                <th scope="col">Състояние</th>
                <th scope="col">Интервал</th>
                <th scope="col">Последно генериране</th>
                <th scope="col">Следващо</th>
                <th scope="col">Редове</th>
                <th scope="col">Пропуснати</th>
                <th scope="col">Последно теглене</th>
              </tr>
            </thead>
            <tbody>
              {(fidove.data ?? []).map((fid) => (
                <tr key={fid.id}>
                  <td>
                    {fid.name}
                    {fid.lastError && (
                      <span className="eksporti__greshka" title={fid.lastError}>
                        {' '}
                        · грешка
                      </span>
                    )}
                  </td>
                  <td>{imeNaVidFid(fid.kind)}</td>
                  <td>{fid.isActive ? 'активен' : 'спрян'}</td>
                  <td>{imeNaInterval(fid.intervalMinutes)}</td>
                  <td>{kogaPalno(fid.lastGeneratedAt)}</td>
                  <td>{sledvashto(fid.lastGeneratedAt, fid.intervalMinutes, fid.isActive)}</td>
                  <td className="eksporti__chislo">{fid.lastProductCount}</td>
                  <td className="eksporti__chislo">{fid.lastSkippedCount}</td>
                  <td>{kogaPalno(fid.lastFetchAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="eksporti__sekciya" aria-label="Импорти">
        <h2>Импорти</h2>

        {importi.data?.length === 0 ? (
          <p className="forma__opisanie">Още няма импорти.</p>
        ) : (
          <table className="eksporti__tablica">
            <thead>
              <tr>
                <th scope="col">Файл</th>
                <th scope="col">Източник</th>
                <th scope="col">Състояние</th>
                <th scope="col">Качен</th>
                <th scope="col">Приключил</th>
                <th scope="col">Продукти</th>
                <th scope="col">Създадени</th>
                <th scope="col">Обновени</th>
                <th scope="col">Пропуснати</th>
                <th scope="col">Грешки</th>
              </tr>
            </thead>
            <tbody>
              {(importi.data ?? []).map((red) => (
                <tr key={red.id}>
                  <td>{red.fileName}</td>
                  <td>{imeNaIztochnik(red.source)}</td>
                  <td>
                    {red.status === 'Running' ? (
                      <strong>тече сега</strong>
                    ) : (
                      imeNaSastoyanieNaImport(red.status)
                    )}
                  </td>
                  <td>{kogaPalno(red.createdAt)}</td>
                  <td>{kogaPalno(red.finishedAt)}</td>
                  <td className="eksporti__chislo">{red.totalProducts}</td>
                  <td className="eksporti__chislo">{red.created}</td>
                  <td className="eksporti__chislo">{red.updated}</td>
                  <td className="eksporti__chislo">{red.skipped}</td>
                  <td className="eksporti__chislo">{red.errors}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="eksporti__sekciya" aria-label="Последни експорти">
        <h2>Последни експорти</h2>

        {eksportniRedove.length === 0 ? (
          <p className="forma__opisanie">Още няма генерирани файлове.</p>
        ) : (
          <table className="eksporti__tablica">
            <thead>
              <tr>
                <th scope="col">Кога</th>
                <th scope="col">Кой</th>
                <th scope="col">Файл</th>
                <th scope="col">Шаблон</th>
                <th scope="col">Формат</th>
                <th scope="col">Редове</th>
                <th scope="col">Продукти</th>
              </tr>
            </thead>
            <tbody>
              {eksportniRedove.map((red) => (
                <tr key={red.id}>
                  <td>{kogaPalno(red.occurredAt)}</td>
                  <td>{red.userEmail}</td>
                  <td>{red.danni.fayl ?? '—'}</td>
                  <td>{red.danni.shablon === 'WooCommerce' ? 'WooCommerce CSV' : 'Наш формат'}</td>
                  <td>{red.danni.format ?? '—'}</td>
                  <td className="eksporti__chislo">{red.danni.redove ?? '—'}</td>
                  <td className="eksporti__chislo">{red.danni.produkti ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </div>
  );
}

const SLEDVASHTO = new Intl.DateTimeFormat('bg-BG', {
  dateStyle: 'medium',
  timeStyle: 'short',
});

/** Следващото генериране: последното плюс интервала. Спрян фид няма следващо. */
function sledvashto(
  lastGeneratedAt: string | null,
  intervalMinutes: number,
  aktiven: boolean,
): string {
  if (!aktiven) {
    return '—';
  }

  if (!lastGeneratedAt) {
    return 'до минута';
  }

  const moment = new Date(lastGeneratedAt).getTime() + intervalMinutes * 60_000;

  return moment <= Date.now() ? 'до минута' : SLEDVASHTO.format(new Date(moment));
}
