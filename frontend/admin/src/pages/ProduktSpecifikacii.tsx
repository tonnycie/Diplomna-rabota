import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { vzemiStoynostite } from '../api/atributi';
import type { AttributeValueItem } from '../api/atributi';
import { opishiGreshka } from '../api/greshki';
import { vzemiSpecifikaciite, zadaiSpecifikaciite } from '../api/produkt-sadarzhanie';
import type { ProductSpecItem, ProductSpecInput } from '../api/produkt-sadarzhanie';

interface ProduktSpecifikaciiProps {
  produktId: string;
  mozheDaPishe: boolean;
}

/** Стойностите на един атрибут, както ги държи екранът. */
interface Izbor {
  valueIds: string[];
  rawValue: string;
  akcent: boolean;
}

const RECHNIKOVI = new Set(['Select', 'MultiSelect', 'Swatch']);

/**
 * Колко акцента препоръчва проучването. Над шест списъкът спира да се
 * сканира — а блокът „Накратко“ съществува именно защото се сканира.
 */
const MNOGO_AKCENTI = 6;

function otSarvara(specs: ProductSpecItem[]): Record<string, Izbor> {
  const izbori: Record<string, Izbor> = {};

  for (const svoystvo of specs) {
    izbori[svoystvo.attributeId] = {
      valueIds: svoystvo.values
        .map((stoynost) => stoynost.attributeValueId)
        .filter((id): id is string => id !== null),
      rawValue: svoystvo.values.find((stoynost) => stoynost.rawValue !== null)?.rawValue ?? '',
      akcent: svoystvo.isHighlight,
    };
  }

  return izbori;
}

function kamZayavka(specs: ProductSpecItem[], izbori: Record<string, Izbor>): ProductSpecInput[] {
  const redove: ProductSpecInput[] = [];

  for (const svoystvo of specs) {
    const izbor = izbori[svoystvo.attributeId];

    if (!izbor) {
      continue;
    }

    // Отметката е на АТРИБУТА, а редовете са по стойност: „материал: месинг
    // и лак“ е едно свойство с две стойности и един акцент. Затова всеки ред
    // на атрибута носи една и съща стойност — половин атрибут отметнат е
    // невъзможно състояние.
    if (RECHNIKOVI.has(svoystvo.inputKind)) {
      for (const attributeValueId of izbor.valueIds) {
        redove.push({
          attributeId: svoystvo.attributeId,
          attributeValueId,
          rawValue: null,
          isHighlight: izbor.akcent,
        });
      }

      continue;
    }

    const tekst = izbor.rawValue.trim();

    if (tekst.length > 0) {
      redove.push({
        attributeId: svoystvo.attributeId,
        attributeValueId: null,
        rawValue: tekst,
        isHighlight: izbor.akcent,
      });
    }
  }

  return redove;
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

interface EdnoSvoystvoProps {
  svoystvo: ProductSpecItem;
  izbor: Izbor;
  mozheDaPishe: boolean;
  onSmyana: (izbor: Izbor) => void;
  onTekst: (izbor: Izbor) => void;
  onNapuskane: () => void;
}

/**
 * Едно свойство: контролът му и отметката „Акцент“ под него.
 *
 * Отметката се вижда само когато свойството ИМА стойност: празно свойство не
 * може да е акцент, а отметка, която не прави нищо, е покана за недоумение.
 */
function EdnoSvoystvo(props: EdnoSvoystvoProps) {
  const { izbor, mozheDaPishe, onSmyana } = props;

  const imaStoynost = izbor.valueIds.length > 0 || izbor.rawValue.trim().length > 0;

  return (
    <div className="prod-svoystvo">
      <Kontrol {...props} />

      {imaStoynost && (
        <label className="prod-akcent">
          <input
            type="checkbox"
            checked={izbor.akcent}
            disabled={!mozheDaPishe}
            onChange={(event) => onSmyana({ ...izbor, akcent: event.target.checked })}
          />
          Акцент
          <span className="prod-akcent__pomosht">
            Показва се в „Накратко“ над описанието.
          </span>
        </label>
      )}
    </div>
  );
}

function Kontrol({
  svoystvo,
  izbor,
  mozheDaPishe,
  onSmyana,
  onTekst,
  onNapuskane,
}: EdnoSvoystvoProps) {
  const rechnikov = RECHNIKOVI.has(svoystvo.inputKind);

  // Речникът се чете по атрибут и се пази в кеша под същия ключ като в
  // матрицата на вариантите: един и същ списък, една заявка.
  const stoynosti = useQuery({
    queryKey: ['atribut-stoynosti', svoystvo.attributeId],
    queryFn: () => vzemiStoynostite(svoystvo.attributeId),
    enabled: rechnikov,
    staleTime: 5 * 60 * 1000,
  });

  const nalichni = (stoynosti.data ?? []).filter(
    (stoynost) => stoynost.isActive || izbor.valueIds.includes(stoynost.id),
  );

  const etiket = (
    <span className="forma__etiket">
      {svoystvo.name}
      {svoystvo.unit && <span className="prod-edinica"> ({svoystvo.unit})</span>}
    </span>
  );

  if (svoystvo.inputKind === 'MultiSelect') {
    return (
      <fieldset className="forma__pole prod-pole--shiroko">
        <legend className="forma__etiket">{svoystvo.name}</legend>

        {nalichni.length === 0 && <p className="prod-prazno">Няма стойности.</p>}

        <div className="prod-otmetki">
          {nalichni.map((stoynost) => (
            <label className="prod-otmetka" key={stoynost.id}>
              <input
                type="checkbox"
                checked={izbor.valueIds.includes(stoynost.id)}
                disabled={!mozheDaPishe}
                onChange={(event) =>
                  onSmyana({
                    ...izbor,
                    valueIds: event.target.checked
                      ? [...izbor.valueIds, stoynost.id]
                      : izbor.valueIds.filter((id) => id !== stoynost.id),
                  })
                }
              />
              {stoynost.name}
            </label>
          ))}
        </div>
      </fieldset>
    );
  }

  if (rechnikov) {
    return (
      <label className="forma__pole">
        {etiket}

        <select
          className="forma__vhod"
          value={izbor.valueIds[0] ?? ''}
          disabled={!mozheDaPishe}
          onChange={(event) =>
            onSmyana({
              ...izbor,
              valueIds: event.target.value === '' ? [] : [event.target.value],
            })
          }
        >
          <option value="">—</option>
          {nalichni.map((stoynost) => (
            <option key={stoynost.id} value={stoynost.id}>
              {stoynost.name}
            </option>
          ))}
        </select>

        {svoystvo.inputKind === 'Swatch' && <Mostra stoynosti={nalichni} izbor={izbor} />}
      </label>
    );
  }

  if (svoystvo.inputKind === 'Boolean') {
    return (
      <label className="forma__pole">
        {etiket}

        <select
          className="forma__vhod"
          value={izbor.rawValue}
          disabled={!mozheDaPishe}
          onChange={(event) => onSmyana({ ...izbor, rawValue: event.target.value })}
        >
          <option value="">—</option>
          <option value="true">да</option>
          <option value="false">не</option>
        </select>
      </label>
    );
  }

  return (
    <label className="forma__pole">
      {etiket}

      <input
        className="forma__vhod"
        type={svoystvo.inputKind === 'Number' ? 'number' : 'text'}
        step={svoystvo.inputKind === 'Number' ? 'any' : undefined}
        value={izbor.rawValue}
        maxLength={400}
        disabled={!mozheDaPishe}
        onChange={(event) => onTekst({ ...izbor, rawValue: event.target.value })}
        onBlur={onNapuskane}
      />

      {svoystvo.inputKind === 'Number' && (
        <span className="forma__podskazka">
          Само числото. Мерната единица е на атрибута — иначе сортирането и
          лентата „от–до“ във филтрите стават невъзможни.
        </span>
      )}
    </label>
  );
}

/** Квадратчето до избраната мостра: цветът се вижда, не само името му. */
function Mostra({ stoynosti, izbor }: { stoynosti: AttributeValueItem[]; izbor: Izbor }) {
  const izbrana = stoynosti.find((stoynost) => stoynost.id === izbor.valueIds[0]);

  if (!izbrana?.swatchHex) {
    return null;
  }

  return (
    <span
      className="atr-mostra"
      style={{
        background: izbrana.swatchHex2
          ? `linear-gradient(135deg, ${izbrana.swatchHex} 50%, ${izbrana.swatchHex2} 50%)`
          : izbrana.swatchHex,
      }}
      aria-hidden="true"
    />
  );
}
