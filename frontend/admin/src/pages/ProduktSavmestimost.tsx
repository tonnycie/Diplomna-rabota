import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { imeNaSastoyanie, tarsiProdukti } from '../api/produkti';
import { vzemiSavmestimostta, zadaiSavmestimostta } from '../api/produkt-sadarzhanie';
import type { CompatibleProduct } from '../api/produkt-sadarzhanie';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { razmeni } from '../podredba';

interface ProduktSavmestimostProps {
  produktId: string;
  mozheDaPishe: boolean;
}

/**
 * Табът „Съвместимост“ (Р44).
 *
 * Двата списъка идват от ЕДНА таблица, прочетена в двете посоки, и двата се
 * редактират тук. Причината е проста: редакторът е на страницата на писалката,
 * когато закача патрончетата, а ако само едната посока се пишеше оттук, той
 * щеше да ги закача от страницата на патрончето.
 *
 * Проучването го брои като задържане: „Консумативите са СЪВМЕСТИМИ с модела,
 * не просто подобни.“ Препоръка „подобни продукти“ на мястото на съвместимост
 * при консумативите е грешка, която струва връщане.
 */
export function ProduktSavmestimost({ produktId, mozheDaPishe }: ProduktSavmestimostProps) {
  const kesh = useQueryClient();

  const [pasvaNa, setPasvaNa] = useState<CompatibleProduct[]>([]);
  const [konsumativi, setKonsumativi] = useState<CompatibleProduct[]>([]);
  const [problem, setProblem] = useState<string | null>(null);

  const savmestimost = useQuery({
    queryKey: ['produkt-savmestimost', produktId],
    queryFn: () => vzemiSavmestimostta(produktId),
  });

  useEffect(() => {
    if (savmestimost.data) {
      setPasvaNa(savmestimost.data.fitsOn);
      setKonsumativi(savmestimost.data.consumables);
    }
  }, [savmestimost.data]);

  const zapis = useMutation({
    mutationFn: (dvete: { pasva: CompatibleProduct[]; kons: CompatibleProduct[] }) =>
      zadaiSavmestimostta(
        produktId,
        dvete.pasva.map((produkt) => produkt.id),
        dvete.kons.map((produkt) => produkt.id),
      ),
    onSuccess: (rezultat) => {
      setProblem(null);
      setPasvaNa(rezultat.fitsOn);
      setKonsumativi(rezultat.consumables);
      kesh.setQueryData(['produkt-savmestimost', produktId], rezultat);
    },
    onError: (greshka) => {
      setProblem(opishiGreshka(greshka, 'Продуктът го няма.'));
      void savmestimost.refetch();
    },
  });

  function zapishi(pasva: CompatibleProduct[], kons: CompatibleProduct[]) {
    setPasvaNa(pasva);
    setKonsumativi(kons);
    zapis.mutate({ pasva, kons });
  }

  if (savmestimost.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (savmestimost.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(savmestimost.error, 'Съвместимостта не се зареди.')}
      </p>
    );
  }

  const zaeti = [produktId, ...pasvaNa.map((p) => p.id), ...konsumativi.map((p) => p.id)];

  return (
    <div className="prod-savmestimost">
      <p className="forma__podskazka">
        Промените в този раздел се записват веднага. Посоката носи смисъла:
        един и същ продукт не може да е и в двата списъка.
      </p>

      {problem && <p className="forma__greshka">{problem}</p>}

      <EdinSpisak
        zaglavie="Съвместими консумативи и аксесоари"
        obyasnenie="Какво пасва на ТОЗИ продукт. Показва се на страницата му като „съвместими консумативи“."
        redove={konsumativi}
        zaeti={zaeti}
        mozheDaPishe={mozheDaPishe}
        onSmyana={(novi) => zapishi(pasvaNa, novi)}
      />

      <EdinSpisak
        zaglavie="Пасва на"
        obyasnenie="На кои инструменти пасва този продукт. Показва се като „подходящо за“ — четене на същите редове от другата страна."
        redove={pasvaNa}
        zaeti={zaeti}
        mozheDaPishe={mozheDaPishe}
        onSmyana={(novi) => zapishi(novi, konsumativi)}
      />

      {zapis.isPending && <span className="forma__znak">Записване…</span>}
    </div>
  );
}

interface EdinSpisakProps {
  zaglavie: string;
  obyasnenie: string;
  redove: CompatibleProduct[];
  zaeti: string[];
  mozheDaPishe: boolean;
  onSmyana: (redove: CompatibleProduct[]) => void;
}

const PAGE_SIZE = 8;

function EdinSpisak({
  zaglavie,
  obyasnenie,
  redove,
  zaeti,
  mozheDaPishe,
  onSmyana,
}: EdinSpisakProps) {
  const [tarsene, setTarsene] = useState('');

  const otlozheno = useOtlozheno(tarsene);

  const nameren = useQuery({
    queryKey: ['produkti-za-savmestimost', otlozheno],
    queryFn: () =>
      tarsiProdukti({
        search: otlozheno,
        categoryId: '',
        includeSubcategories: false,
        brandId: '',
        tagId: '',
        kind: '',
        status: '',
        lowStock: '',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: PAGE_SIZE,
      }),
    enabled: otlozheno.trim().length >= 2,
  });

  function premesti(nomer: number, posoka: -1 | 1) {
    const kam = nomer + posoka;

    if (kam < 0 || kam >= redove.length) {
      return;
    }

    onSmyana(razmeni(redove, nomer, kam));
  }

  const predlozheni = (nameren.data?.items ?? []).filter((red) => !zaeti.includes(red.id));

  return (
    <section className="prod-grupa">
      <h3 className="prod-grupa__zaglavie">{zaglavie}</h3>
      <p className="forma__podskazka">{obyasnenie}</p>

      {redove.length === 0 ? (
        <p className="prod-prazno">Няма закачени продукти.</p>
      ) : (
        <ul className="prod-savmestimost__spisak">
          {redove.map((produkt, nomer) => (
            <li key={produkt.id}>
              {produkt.thumbUrl ? (
                <img
                  className="prod-plochka"
                  src={produkt.thumbUrl}
                  alt=""
                  width={32}
                  height={32}
                  loading="lazy"
                />
              ) : (
                <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
              )}

              <span className="prod-savmestimost__ime">
                <Link to={`/produkti/${produkt.id}`} className="tabl__vrazka">
                  {produkt.name}
                </Link>

                <span className="prod-ime__red">
                  {produkt.brandName ?? '—'} · {imeNaSastoyanie(produkt.status)}
                </span>
              </span>

              {mozheDaPishe && (
                <span className="prod-tabl__deystviya">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={nomer === 0}
                    aria-label={`Премести ${produkt.name} нагоре`}
                    onClick={() => premesti(nomer, -1)}
                  >
                    ↑
                  </button>

                  <button
                    type="button"
                    className="forma__but"
                    disabled={nomer === redove.length - 1}
                    aria-label={`Премести ${produkt.name} надолу`}
                    onClick={() => premesti(nomer, 1)}
                  >
                    ↓
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    onClick={() =>
                      onSmyana(redove.filter((drug) => drug.id !== produkt.id))
                    }
                  >
                    Махни
                  </button>
                </span>
              )}
            </li>
          ))}
        </ul>
      )}

      {mozheDaPishe && (
        <div className="prod-savmestimost__tarsene">
          <input
            className="forma__vhod"
            type="search"
            value={tarsene}
            placeholder="Търси продукт по име или артикулен номер…"
            aria-label={`Добави към „${zaglavie}“`}
            onChange={(event) => setTarsene(event.target.value)}
          />

          {otlozheno.trim().length >= 2 && (
            <ul className="prod-savmestimost__predlozheni">
              {nameren.isPending && <li className="prod-prazno">Търси…</li>}

              {!nameren.isPending && predlozheni.length === 0 && (
                <li className="prod-prazno">Няма нови резултати по това търсене.</li>
              )}

              {predlozheni.map((red) => (
                <li key={red.id}>
                  <button
                    type="button"
                    className="forma__but"
                    onClick={() => {
                      onSmyana([
                        ...redove,
                        {
                          id: red.id,
                          name: red.name,
                          slug: red.slug,
                          kind: red.kind,
                          status: red.status,
                          brandName: red.brandName,
                          mainImageMediaAssetId: red.mainImageMediaAssetId,
                          thumbUrl: red.mainImageMediaAssetId
                            ? `/media/${red.mainImageMediaAssetId}/thumb`
                            : null,
                          minPrice: red.minPrice,
                          sortOrder: redove.length,
                        },
                      ]);

                      setTarsene('');
                    }}
                  >
                    {red.name}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </section>
  );
}
