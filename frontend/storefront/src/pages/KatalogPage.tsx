import { useEffect, useState } from 'react';

import type { Adres } from '../adres';
import { apiGet } from '../api/client';
import {
  adresNaApi,
  bezFiltri,
  sas,
  sObarnatFiltar,
  sPodredba,
  sStranica,
  useKatalog,
  type Karta,
  type KatalogStranica,
} from '../api/katalog';
import { FiltarenPanel } from '../components/katalog/FiltarenPanel';
import { LentaKontroli, PrilozheniFiltri } from '../components/katalog/LentaKontroli';
import { LentaUsloviya } from '../components/katalog/LentaUsloviya';
import { MobilnaLenta } from '../components/katalog/MobilnaLenta';
import { PraznoSastoyanie } from '../components/katalog/PraznoSastoyanie';
import { ProduktovaKarta } from '../components/katalog/ProduktovaKarta';
import { PromotiraniFiltri } from '../components/katalog/PromotiraniFiltri';
import { Strinicirane } from '../components/katalog/Strinicirane';
import './Katalog.css';

/**
 * Категорийната страница и страницата с резултати от търсене — един изглед,
 * защото решетката, филтрите, подредбата и страницирането са едни и същи.
 * Различно е само какво стои в главата.
 *
 * Шестте пласта от проучването, в реда на макета: ориентация (трохи, H1,
 * брой, въведение) · стесняване (категории, филтри) · контрол (подредба,
 * приложени филтри) · списък (решетка, зареждане, празен резултат) · доверие
 * (лента условия, съдържание под списъка) · справочник (футър, от Етап 0).
 */
export function KatalogPage({ adres }: { adres: Adres }) {
  const { data, isPending, isFetching, error } = useKatalog(adres.path, adres.search);

  // Дозаредените страници от „Зареди още“. Нулират се при всяка промяна на
  // филтрите или подредбата: списък, слепен от две различни заявки, показва
  // продукти, които не отговарят на лентата с филтри.
  const [dopalnitelni, setDopalnitelni] = useState<Karta[]>([]);
  const [poslednaZaredena, setPoslednaZaredena] = useState(1);
  const [zarezhdaOshte, setZarezhdaOshte] = useState(false);

  // Филтърното чекмедже на мобилно. На десктоп класът не прави нищо —
  // панелът си е в колоната.
  const [panelOtvoren, setPanelOtvoren] = useState(false);

  useEffect(() => {
    setDopalnitelni([]);
    setPoslednaZaredena(data?.page ?? 1);
  }, [adres.path, adres.search, data?.page]);

  if (error !== null) {
    return (
      <main className="wrap katalog" id="sadarzhanie">
        <h1>Списъкът не се зареди</h1>
        <p>
          Опитайте пак след малко. Ако адресът съдържа филтър, който магазинът не
          познава, махнете го.
        </p>
      </main>
    );
  }

  if (data === undefined) {
    return (
      <main className="wrap katalog" id="sadarzhanie">
        <p className="katalog__zarezhda">{isPending ? 'Зарежда…' : ''}</p>
      </main>
    );
  }

  const vsichki = [...data.items, ...dopalnitelni];
  const ot = data.total === 0 ? 0 : (data.page - 1) * data.pageSize + 1;
  const do_ = Math.min(ot + vsichki.length - 1, data.total);

  function idi(query: string) {
    adres.idi(sas(data!.path, query));
  }

  function obarni(klyuch: string, stoynost: string) {
    idi(sObarnatFiltar(adres.search, klyuch, stoynost));
  }

  async function zarediOshte() {
    const sledvashta = poslednaZaredena + 1;

    setZarezhdaOshte(true);

    try {
      // Адресът се строи от СЪЩИЯ помощник, който ползва и `useKatalog`:
      // два преписа биха се разминали при първия нов обхват — а точно това
      // стана в Етап 8.5, когато марката и тагът се добавиха.
      const query = sStranica(adres.search, sledvashta);
      const sled = await apiGet<KatalogStranica>(
        adresNaApi(adres.path, query === '' ? '' : `?${query}`),
      );

      setDopalnitelni((predishni) => [...predishni, ...sled.items]);
      setPoslednaZaredena(sledvashta);
    } finally {
      setZarezhdaOshte(false);
    }
  }

  // Плочките: надолу към подкатегориите, или настрани към съседните.
  // Макетът държи тази връзка в горната част на филтърния панел (решение Р72).
  const plochki = data.subcategories.length > 0 ? data.subcategories : data.siblings;
  const zaglavieNaPlochkite = data.subcategories.length > 0 ? 'В тази категория' : 'Съседни категории';

  // Р66: промотираният филтър стои НАД решетката, а не в лентата отстрани.
  // Разделянето е тук, а не в панела, защото двете места са две места — един
  // и същ филтър на двете би искал от посетителя да разбере кое от двете
  // отмята кое.
  const promotirani = data.facets.filter((faset) => faset.isPromoted);
  const vLentata = data.facets.filter((faset) => !faset.isPromoted);

  return (
    <>
      <div className="wrap katalog__glava">
        {data.breadcrumbs.length > 0 && (
          <nav aria-label="Навигационна пътека">
            <ol className="trohi">
              {data.breadcrumbs.map((troha, nomer) => (
                <li key={troha.url}>
                  {nomer === data.breadcrumbs.length - 1 ? (
                    <span aria-current="page">{troha.name}</span>
                  ) : (
                    <a href={troha.url}>{troha.name}</a>
                  )}
                </li>
              ))}
            </ol>
          </nav>
        )}

        {/* Логото на марката (Етап 4 на задачата „Марки“): скелет без
            дизайнерски претенции — дизайнът идва с витринната задача. */}
        {data.logoMediaAssetId !== null && (
          <img
            className="katalog__logo"
            src={`/media/${data.logoMediaAssetId}/thumb`}
            alt=""
            height={48}
            loading="lazy"
          />
        )}

        <h1>{data.title}</h1>

        {/* Р71: най-много две изречения горе. Останалото е под списъка —
            при конкурента 336 px текст изтласкват решетката на 763 px от
            900-пикселов екран. */}
        {data.intro !== null && <p className="katalog__vavedenie">{data.intro}</p>}
      </div>

      <main className="wrap katalog" id="sadarzhanie">
        <PromotiraniFiltri faseti={promotirani} onObarni={obarni} />

        <div className="katalog__koloni">
          {panelOtvoren && (
            <button
              type="button"
              className="panel__scrim"
              aria-label="Затвори филтрите"
              onClick={() => setPanelOtvoren(false)}
            />
          )}

          <aside
            className={panelOtvoren ? 'panel panel--otvoren' : 'panel'}
            aria-label="Стесняване на резултатите"
          >
            <FiltarenPanel
              faseti={vLentata}
              nyamaNikakvi={data.facets.length === 0}
              plochki={plochki}
              zaglavieNaPlochkite={zaglavieNaPlochkite}
              imaPrilozheni={data.applied.length > 0}
              onObarni={obarni}
              onIzchisti={() => idi(bezFiltri(adres.search))}
            />
          </aside>

          <div className="katalog__spisak">
            <LentaKontroli
              ot={ot}
              do_={do_}
              obshto={data.total}
              podredbi={data.sorts}
              onPodredba={(stoynost) => idi(sPodredba(adres.search, stoynost))}
            />

            <PrilozheniFiltri
              chipove={data.applied}
              onMahni={obarni}
              onIzchisti={() => idi(bezFiltri(adres.search))}
            />

            {vsichki.length > 0 ? (
              <>
                <div className={isFetching ? 'grid grid--zarezhda' : 'grid'} id="spisak">
                  {vsichki.map((karta) => (
                    <ProduktovaKarta key={karta.id} karta={karta} />
                  ))}
                </div>

                <Strinicirane
                  stranica={data.page}
                  stranici={data.pages}
                  pokazani={vsichki.length}
                  obshto={data.total}
                  adresNaStranica={(nomer) => sas(data.path, sStranica(adres.search, nomer))}
                  onZarediOshte={zarediOshte}
                  zarezhda={zarezhdaOshte}
                />
              </>
            ) : (
              <PraznoSastoyanie
                chipove={data.applied}
                predlozheniya={data.suggestions}
                onMahni={obarni}
                onIzchisti={() => idi(bezFiltri(adres.search))}
              />
            )}
          </div>
        </div>

        <LentaUsloviya />

        {/* Съдържанието под списъка (секция 15): тук е правилното му място —
            посетителят, стигнал дотук, иска да се образова, а търсачката търси
            уникален текст. */}
        {data.belowContent !== null && (
          <section className="katalog__sadarzhanie" aria-label="За категорията">
            <p>{data.belowContent}</p>
          </section>
        )}
      </main>

      <MobilnaLenta
        broyFiltri={data.applied.length}
        obshto={data.total}
        podredba={data.sorts.find((red) => red.selected)?.label ?? ''}
        onFiltri={() => setPanelOtvoren(true)}
      />
    </>
  );
}
