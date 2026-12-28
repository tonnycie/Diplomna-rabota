import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { vzemiSpecifikaciite, zadaiSpecifikaciite } from '../api/produkt-sadarzhanie';
import type { ProductSpecItem, ProductSpecInput } from '../api/produkt-sadarzhanie';
import {
  EdnoSvoystvo,
  kamZayavka,
  MNOGO_AKCENTI,
  otSarvara,
} from '../components/SvoystvoKontrol';
import type { Izbor } from '../components/SvoystvoKontrol';

interface ProduktSpecifikaciiProps {
  produktId: string;
  mozheDaPishe: boolean;
}

/**
 * Табът „Спецификации“.
 *
 * Наборът е онзи на КАТЕГОРИЯТА (Р37): същият списък, който рисува лентата с
 * филтри отстрани. Така свойството, по което се филтрира, и свойството, което
 * се показва в таблицата, не могат да се разминат.
 *
 * Записва веднага при избор от речник и при напускане на текстово поле — както
 * галерията. Празната стойност значи „без това свойство“: редът просто не се
 * праща.
 */
export function ProduktSpecifikacii({ produktId, mozheDaPishe }: ProduktSpecifikaciiProps) {
  const kesh = useQueryClient();

  const [izbori, setIzbori] = useState<Record<string, Izbor>>({});
  const [problem, setProblem] = useState<string | null>(null);

  const svoystva = useQuery({
    queryKey: ['produkt-specifikacii', produktId],
    queryFn: () => vzemiSpecifikaciite(produktId),
  });

  useEffect(() => {
    if (svoystva.data) {
      setIzbori(otSarvara(svoystva.data.specs));
    }
  }, [svoystva.data]);

  const zapis = useMutation({
    mutationFn: (redove: ProductSpecInput[]) => zadaiSpecifikaciite(produktId, redove),
    onSuccess: (rezultat) => {
      setProblem(null);
      setIzbori(otSarvara(rezultat.specs));
      kesh.setQueryData(['produkt-specifikacii', produktId], rezultat);
    },
    onError: (greshka) => {
      setProblem(opishiGreshka(greshka, 'Продуктът го няма.'));
      void svoystva.refetch();
    },
  });

  const spisak = svoystva.data?.specs ?? [];

  // Броят акценти се чете от СЪСТОЯНИЕТО на екрана, не от отговора: иначе
  // предупреждението ще се появява един запис по-късно от отметката.
  const akcenti = Object.values(izbori).filter((izbor) => izbor.akcent).length;

  function zapishi(novi: Record<string, Izbor>) {
    setIzbori(novi);
    zapis.mutate(kamZayavka(spisak, novi));
  }

  const grupi = useMemo(() => {
    const poGrupa = new Map<string, ProductSpecItem[]>();

    for (const svoystvo of spisak) {
      // Извън набора на категорията — своя група най-долу: това са стойности,
      // останали от предишна категория, и редакторът трябва да ги види, а не
      // да ги намери случайно.
      const klyuch = svoystvo.inCategorySet
        ? (svoystvo.groupName ?? 'Без група')
        : '\u0000izvan';

      const veche = poGrupa.get(klyuch);

      if (veche) {
        veche.push(svoystvo);
      } else {
        poGrupa.set(klyuch, [svoystvo]);
      }
    }

    return [...poGrupa.entries()];
  }, [spisak]);

  if (svoystva.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (svoystva.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(svoystva.error, 'Спецификациите не се заредиха.')}
      </p>
    );
  }

  return (
    <div className="prod-specifikacii">
      <p className="forma__podskazka">
        Полетата идват от набора на категорията. Промените се записват веднага.
      </p>

      {svoystva.data?.inheritedFromName && (
        <p className="kat-filtri__nasledeni">
          Наборът е наследен от „{svoystva.data.inheritedFromName}“. Промяна на
          набора става в екрана на категорията.
        </p>
      )}

      {problem && <p className="forma__greshka">{problem}</p>}

      {/* Предупреждение, не забрана: редакторът познава продукта си. Но над
          шест акцента блокът „Накратко“ спира да се сканира — а той
          съществува точно защото се сканира. */}
      {akcenti > MNOGO_AKCENTI && (
        <p className="forma__podskazka" role="status">
          {akcenti} акцента. Над шест блокът „Накратко“ спира да се чете с поглед —
          две до шест според типа на продукта.
        </p>
      )}

      {spisak.length === 0 && (
        <p className="prod-prazno">
          Категорията няма набор от свойства. Наборът се задава в екрана на
          категорията, в таба „Филтри“.
        </p>
      )}

      {grupi.map(([ime, redove]) => (
        <section className="prod-grupa" key={ime}>
          <h3 className="prod-grupa__zaglavie">
            {ime === '\u0000izvan' ? 'Извън набора на категорията' : ime}
          </h3>

          {ime === '\u0000izvan' && (
            <p className="forma__podskazka">
              Стойности, останали от предишна категория. Изчистването им е
              ръчно: тихото триене при преместване би изхвърлило работа без
              следа.
            </p>
          )}

          <div className="prod-reshetka">
            {redove.map((svoystvo) => (
              <EdnoSvoystvo
                key={svoystvo.attributeId}
                svoystvo={svoystvo}
                izbor={
                  izbori[svoystvo.attributeId] ?? { valueIds: [], rawValue: '', akcent: false }
                }
                mozheDaPishe={mozheDaPishe}
                onSmyana={(izbor) => zapishi({ ...izbori, [svoystvo.attributeId]: izbor })}
                onTekst={(izbor) =>
                  setIzbori((predishni) => ({ ...predishni, [svoystvo.attributeId]: izbor }))
                }
                onNapuskane={() => zapis.mutate(kamZayavka(spisak, izbori))}
              />
            ))}
          </div>
        </section>
      ))}

      {zapis.isPending && <span className="forma__znak">Записване…</span>}
    </div>
  );
}
