import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { sazdayAtribut, sazdayStoynost, tarsiAtributi, VIDOVE, vidSpored } from '../api/atributi';
import type { AttributeDetail, AttributeValueItem } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import type { ProductDetail } from '../api/produkti';
import { vzemiSpecifikaciite, zadaiSpecifikaciite } from '../api/produkt-sadarzhanie';
import type { ProductSpecItem, ProductSpecInput } from '../api/produkt-sadarzhanie';
import { useAuth } from '../auth/AuthProvider';
import { Pomosht } from '../components/Pomosht';
import {
  EdnoSvoystvo,
  kamZayavka,
  MNOGO_AKCENTI,
  otSarvara,
  RECHNIKOVI,
} from '../components/SvoystvoKontrol';
import type { Izbor } from '../components/SvoystvoKontrol';

// Контролите са общи със стария таб „Спецификации“ и стиловете им са там.
import './Produkti.css';
import './Atributi.css';
import './ProduktAtributi.css';

/** Текстовете на собственика (прави се на „ти“, като целия панел). */
const TEKSTOVE = {
  lenta:
    'Попълни свойствата, по които клиентите търсят и сравняват: материал, перо, механизъм. '
    + 'Попълненото излиза в таблицата „Спецификации“, в „Накратко“ при акцент и във филтрите '
    + 'на категорията.',
  dobaviSashtestvuvasht:
    'Закача атрибут извън набора на категорията. Самият набор се управлява от екрана на '
    + 'категорията, таб „Филтри“.',
  dobaviNov:
    'Създава нов атрибут за целия магазин и го попълва тук. После видът и стойностите му се '
    + 'управляват от „Продукти → Атрибути“.',
};

/** Ключът на зоната „Извън набора“ — не може да е име на група. */
const IZVAN = '\u0000izvan';

const PRAZEN: Izbor = { valueIds: [], rawValue: '', akcent: false };

interface ProduktAtributiProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** Отворен ли е табът: дотогава нищо не се чете. */
  active: boolean;
  editable: boolean;
}

/**
 * Табът „Атрибути“ (Р216, Р217): спецификациите на продукта (Р43) с лицето на
 * WooCommerce — инфо-лента, ред-хармоника на атрибут, „Добави съществуващ“,
 * „Добавяне на нов“, „Създаване на стойност“. Наборът идва от категорията
 * (Р37), записва се веднага, без свой бутон (И1).
 */
export function ProduktAtributi({ product, active, editable }: ProduktAtributiProps) {
  return product ? (
    <Svoystvata productId={product.id} active={active} editable={editable} />
  ) : (
    <p className="forma__podskazka">Запиши продукта, после попълни свойствата.</p>
  );
}

interface SvoystvataProps {
  productId: string;
  active: boolean;
  editable: boolean;
}

function Svoystvata({ productId, active, editable }: SvoystvataProps) {
  const kesh = useQueryClient();

  const [izbori, setIzbori] = useState<Record<string, Izbor>>({});

  /** Локално закачени атрибути: в базата влизат чак с първата стойност. */
  const [dobaveni, setDobaveni] = useState<ProductSpecItem[]>([]);

  const [sviti, setSviti] = useState<ReadonlySet<string>>(new Set());
  const [otvorenNov, setOtvorenNov] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  /** Атрибутът, чийто контрол да вземе фокуса при следващото рисуване. */
  const [fokus, setFokus] = useState<string | null>(null);

  const koren = useRef<HTMLDivElement>(null);

  // Същият ключ като стария таб „Спецификации“: един ресурс, един кеш.
  const svoystva = useQuery({
    queryKey: ['produkt-specifikacii', productId],
    queryFn: () => vzemiSpecifikaciite(productId),
    enabled: active,
  });

  useEffect(() => {
    const danni = svoystva.data;

    if (!danni) {
      return;
    }

    const naSarvara = new Set(danni.specs.map((svoystvo) => svoystvo.attributeId));

    setIzbori((stari) => {
      const novi = otSarvara(danni.specs);

      // Локално закачените редове пазят написаното: сървърът още не ги знае.
      for (const [id, izbor] of Object.entries(stari)) {
        if (!naSarvara.has(id)) {
          novi[id] = izbor;
        }
      }

      return novi;
    });
  }, [svoystva.data]);

  // Фокусът отива в контрола на новия ред, щом редът вече е нарисуван.
  useEffect(() => {
    if (!fokus) {
      return;
    }

    koren.current
      ?.querySelector<HTMLElement>(`[data-atribut="${fokus}"] :is(select, input, textarea)`)
      ?.focus();
    setFokus(null);
  }, [fokus, dobaveni]);

  const zapis = useMutation({
    mutationFn: (redove: ProductSpecInput[]) => zadaiSpecifikaciite(productId, redove),
    onSuccess: (rezultat) => {
      setProblem(null);
      kesh.setQueryData(['produkt-specifikacii', productId], rezultat);
    },
    onError: (greshka) => {
      // Отказ → съобщение + връщане на прочетеното, по образеца на стария таб.
      setProblem(opishiGreshka(greshka, 'Продуктът го няма.'));
      void svoystva.refetch();
    },
  });

  const otgovor = svoystva.data?.specs ?? [];
  const naSarvara = useMemo(
    () => new Set(otgovor.map((svoystvo) => svoystvo.attributeId)),
    [otgovor],
  );

  // Местният списък: серверният + локално добавените. Добавен ред, който
  // сървърът вече връща (има стойност), се рисува от серверния си ред.
  const spisak = useMemo(
    () => [...otgovor, ...dobaveni.filter((red) => !naSarvara.has(red.attributeId))],
    [otgovor, dobaveni, naSarvara],
  );

  const akcenti = Object.values(izbori).filter((izbor) => izbor.akcent).length;

  function zapishi(novi: Record<string, Izbor>, redove: ProductSpecItem[] = spisak) {
    setIzbori(novi);
    setProblem(null);
    zapis.mutate(kamZayavka(redove, novi));
  }

  /**
   * „Премахване“ = изчистване на стойностите (И4): ред от набора остава
   * празен, ред извън набора изчезва от отговора. Без диалог — връщането е
   * един избор.
   */
  function premahni(svoystvo: ProductSpecItem) {
    const izbor = izbori[svoystvo.attributeId];
    const imashe =
      (izbor && (izbor.valueIds.length > 0 || izbor.rawValue.trim() !== ''))
      || svoystvo.values.length > 0;

    if (!svoystvo.inCategorySet) {
      setDobaveni((predishni) =>
        predishni.filter((red) => red.attributeId !== svoystvo.attributeId));
    }

    const novi = { ...izbori, [svoystvo.attributeId]: PRAZEN };

    if (imashe) {
      zapishi(novi);
    } else {
      // Празен локален ред живее само на екрана: няма какво да се записва.
      setIzbori(novi);
    }
  }

  /** „Добави съществуващ атрибут“ (И5): разгънат празен ред с фокус в контрола. */
  function zakachi(atribut: NalichenAtribut) {
    const red: ProductSpecItem = {
      attributeId: atribut.id,
      name: atribut.name,
      slug: atribut.slug,
      inputKind: atribut.inputKind,
      unit: atribut.unit,
      attributeGroupId: atribut.attributeGroupId,
      groupName: atribut.groupName,
      groupSortOrder: Number.MAX_SAFE_INTEGER,
      sortOrder: atribut.sortOrder,
      inCategorySet: false,
      isHighlight: false,
      values: [],
    };

    setDobaveni((predishni) => [...predishni, red]);
    setIzbori((predishni) => ({ ...predishni, [red.attributeId]: PRAZEN }));
    setSviti((predishni) => bezKlyuch(predishni, red.attributeId));
    setFokus(red.attributeId);
  }

  /** „Добавяне на нов“ (И6): редът на новия атрибут, попълнен и записан. */
  function priemiNov(red: ProductSpecItem, izbor: Izbor | null) {
    setDobaveni((predishni) => [...predishni, red]);

    if (izbor) {
      zapishi({ ...izbori, [red.attributeId]: izbor }, [...spisak, red]);
    } else {
      setIzbori((predishni) => ({ ...predishni, [red.attributeId]: PRAZEN }));
    }

    setFokus(red.attributeId);
  }

  /** „Създаване на стойност“ (И7): новата стойност се избира и се записва. */
  function izberiNova(svoystvo: ProductSpecItem, nova: AttributeValueItem) {
    const izbor = izbori[svoystvo.attributeId] ?? PRAZEN;

    zapishi({
      ...izbori,
      [svoystvo.attributeId]: {
        ...izbor,
        valueIds:
          svoystvo.inputKind === 'MultiSelect' ? [...izbor.valueIds, nova.id] : [nova.id],
        rawValue: '',
      },
    });
  }

  // Списъкът за „Добави съществуващ“: активните минус вече показаните.
  // Таванът на сървъра е 100 на страница — атрибутите на магазина са малко.
  const nalichni = useQuery({
    queryKey: ['atributi', 'spisak-za-zakachane'],
    queryFn: () =>
      tarsiAtributi({
        search: '',
        kind: '',
        groupId: '',
        isVariantAxis: '',
        isFilterable: '',
        isActive: 'true',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: 100,
      }),
    enabled: active && editable,
    staleTime: 5 * 60 * 1000,
  });

  const pokazani = new Set(spisak.map((svoystvo) => svoystvo.attributeId));
  const zaZakachane = (nalichni.data?.items ?? []).filter(
    (atribut) => !pokazani.has(atribut.id),
  );

  const grupi = useMemo(() => {
    const poGrupa = new Map<string, ProductSpecItem[]>();

    for (const svoystvo of spisak) {
      // Извън набора на категорията — своя зона най-долу, както в стария таб.
      const klyuch = svoystvo.inCategorySet ? (svoystvo.groupName ?? 'Без група') : IZVAN;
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
    return <p className="forma__podskazka">Зарежда…</p>;
  }

  if (svoystva.error && !svoystva.data) {
    return (
      <p className="forma__greshka" role="alert">
        {opishiGreshka(svoystva.error, 'Продуктът го няма.')}
      </p>
    );
  }

  return (
    <div className="prod-atr" ref={koren}>
      <Lenta />

      {editable && (
        <p className="forma__podskazka">
          Промените в този раздел се записват веднага.
          <span role="status">{zapis.isPending && ' Записва…'}</span>
        </p>
      )}

      {svoystva.data?.inheritedFromName && (
        <p className="kat-filtri__nasledeni">
          Наборът е наследен от „{svoystva.data.inheritedFromName}“. Промяна на
          набора става в екрана на категорията.
        </p>
      )}

      {editable && (
        <div className="prod-atr__deystviya">
          <button
            type="button"
            className="forma__but"
            aria-expanded={otvorenNov}
            onClick={() => setOtvorenNov((otvoren) => !otvoren)}
          >
            Добавяне на нов
          </button>
          <Pomosht label="Добавяне на нов" text={TEKSTOVE.dobaviNov} />

          {zaZakachane.length > 0 && (
            <>
              <select
                className="forma__vhod prod-atr__izbor"
                aria-label="Добави съществуващ атрибут"
                value=""
                onChange={(event) => {
                  const atribut = zaZakachane.find((red) => red.id === event.target.value);

                  if (atribut) {
                    zakachi(atribut);
                  }
                }}
              >
                <option value="">Добави съществуващ атрибут</option>
                {zaZakachane.map((atribut) => (
                  <option key={atribut.id} value={atribut.id}>
                    {atribut.name}
                  </option>
                ))}
              </select>
              <Pomosht
                label="Добави съществуващ атрибут"
                text={TEKSTOVE.dobaviSashtestvuvasht}
              />
            </>
          )}
        </div>
      )}

      {otvorenNov && (
        <FormaZaNov onDobaven={priemiNov} onZatvori={() => setOtvorenNov(false)} />
      )}

      {problem && (
        <p className="forma__greshka" role="alert">
          {problem}
        </p>
      )}

      {/* Предупреждение, не забрана: редакторът познава продукта си (Р80). */}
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
        <section className="prod-atr__grupa" key={ime}>
          <h3 className="prod-grupa__zaglavie">
            {ime === IZVAN ? 'Извън набора на категорията' : ime}
          </h3>

          {ime === IZVAN && (
            <p className="forma__podskazka">
              Стойности, останали от предишна категория, и ръчно закачени
              атрибути. Изчистването им е ръчно: тихото триене при преместване
              би изхвърлило работа без следа.
            </p>
          )}

          <div className="prod-atr__spisak">
            {redove.map((svoystvo) => (
              <Red
                key={svoystvo.attributeId}
                svoystvo={svoystvo}
                izbor={izbori[svoystvo.attributeId] ?? PRAZEN}
                svit={sviti.has(svoystvo.attributeId)}
                editable={editable}
                onSvivane={() =>
                  setSviti((predishni) =>
                    predishni.has(svoystvo.attributeId)
                      ? bezKlyuch(predishni, svoystvo.attributeId)
                      : new Set(predishni).add(svoystvo.attributeId))
                }
                onPremahvane={() => premahni(svoystvo)}
                onSmyana={(izbor) => zapishi({ ...izbori, [svoystvo.attributeId]: izbor })}
                onTekst={(izbor) =>
                  setIzbori((predishni) => ({
                    ...predishni,
                    [svoystvo.attributeId]: izbor,
                  }))
                }
                onNapuskane={() => zapis.mutate(kamZayavka(spisak, izbori))}
                onNovaStoynost={(nova) => izberiNova(svoystvo, nova)}
              />
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}

type NalichenAtribut = {
  id: string;
  name: string;
  slug: string;
  inputKind: string;
  unit: string | null;
  attributeGroupId: string | null;
  groupName: string | null;
  sortOrder: number;
};

function bezKlyuch(mnozhestvo: ReadonlySet<string>, klyuch: string): Set<string> {
  const novo = new Set(mnozhestvo);

  novo.delete(klyuch);

  return novo;
}

/**
 * Инфо-лентата (И2), с работещ X: затварянето се помни на машината за всеки
 * служител, както настройките на изгледа. Недостъпно хранилище не чупи таба —
 * лентата просто се показва пак.
 */
function Lenta() {
  const { user } = useAuth();
  const klyuch = `pero.atributi-lenta.${user?.id}`;

  const [skrita, setSkrita] = useState(() => {
    try {
      return user ? window.localStorage.getItem(klyuch) === '1' : false;
    } catch {
      return false;
    }
  });

  if (skrita) {
    return null;
  }

  return (
    <div className="prod-atr__lenta">
      <p className="prod-atr__lenta-tekst">{TEKSTOVE.lenta}</p>
      <button
        type="button"
        className="prod-atr__lenta-x"
        aria-label="Скрий съвета"
        onClick={() => {
          setSkrita(true);

          try {
            if (user) {
              window.localStorage.setItem(klyuch, '1');
            }
          } catch {
            // Изборът важи до презареждането: загубена настройка не е грешка.
          }
        }}
      >
        ×
      </button>
    </div>
  );
}

interface RedProps {
  svoystvo: ProductSpecItem;
  izbor: Izbor;
  svit: boolean;
  editable: boolean;
  onSvivane: () => void;
  onPremahvane: () => void;
  onSmyana: (izbor: Izbor) => void;
  onTekst: (izbor: Izbor) => void;
  onNapuskane: () => void;
  onNovaStoynost: (nova: AttributeValueItem) => void;
}

/**
 * Ред-хармоника на атрибут (И4): глава с името и попълненото накратко,
 * „Разгръщане/Затваряне“ и „Премахване“. Разгънат по подразбиране —
 * попълването е целта на таба; хармониката е за дългите набори.
 */
function Red({
  svoystvo,
  izbor,
  svit,
  editable,
  onSvivane,
  onPremahvane,
  onSmyana,
  onTekst,
  onNapuskane,
  onNovaStoynost,
}: RedProps) {
  const id = useId();

  return (
    <section className="prod-atr__red" data-atribut={svoystvo.attributeId}>
      <header className="prod-atr__glava">
        <span className="prod-atr__ime" id={id}>
          {svoystvo.name}
        </span>
        <span className="prod-atr__nakratko">{nakratko(svoystvo)}</span>

        <span className="prod-atr__butoni">
          {editable && (
            <button
              type="button"
              className="prod-strana__vrazka prod-strana__vrazka--opasno"
              onClick={onPremahvane}
            >
              Премахване
            </button>
          )}
          <button
            type="button"
            className="prod-strana__vrazka"
            aria-expanded={!svit}
            aria-describedby={id}
            onClick={onSvivane}
          >
            {svit ? 'Разгръщане' : 'Затваряне'}
          </button>
        </span>
      </header>

      {!svit && (
        <div className="prod-atr__tyalo">
          <EdnoSvoystvo
            svoystvo={svoystvo}
            izbor={izbor}
            mozheDaPishe={editable}
            onSmyana={onSmyana}
            onTekst={onTekst}
            onNapuskane={onNapuskane}
          />

          {/* Мострата не изисква цвят, затова бутонът стои и при нея; цветът
              се слага после от екрана „Атрибути“. */}
          {editable && RECHNIKOVI.has(svoystvo.inputKind) && (
            <NovaStoynost svoystvo={svoystvo} onSazdadena={onNovaStoynost} />
          )}
        </div>
      )}
    </section>
  );
}

/** Попълненото накратко за главата: имената на стойностите или суровата стойност. */
function nakratko(svoystvo: ProductSpecItem): string {
  const chasti = svoystvo.values
    .map((stoynost) => stoynost.valueName ?? surovaZaHora(svoystvo, stoynost.rawValue))
    .filter((tekst): tekst is string => tekst !== null);

  return chasti.join(', ');
}

function surovaZaHora(svoystvo: ProductSpecItem, surova: string | null): string | null {
  if (surova === null) {
    return null;
  }

  if (svoystvo.inputKind === 'Boolean') {
    return surova === 'true' ? 'да' : 'не';
  }

  return svoystvo.unit ? `${surova} ${svoystvo.unit}` : surova;
}

interface NovaStoynostProps {
  svoystvo: ProductSpecItem;
  onSazdadena: (nova: AttributeValueItem) => void;
}

/**
 * „Създаване на стойност“ (И7): нова стойност в речника направо от таба.
 * Кешът `['atribut-stoynosti', …]` се обновява веднага — със `staleTime` от 5
 * минути новата стойност иначе „изчезва“ за 5 минути, и тук, и в стария таб.
 */
function NovaStoynost({ svoystvo, onSazdadena }: NovaStoynostProps) {
  const kesh = useQueryClient();
  const id = useId();
  const [ime, setIme] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);

  const zapis = useMutation({
    mutationFn: (chisto: string) =>
      sazdayStoynost(svoystvo.attributeId, {
        name: chisto,
        shortLabel: null,
        slug: null,
        swatchHex: null,
        swatchHex2: null,
        swatchMediaAssetId: null,
        description: null,
        isActive: true,
      }),
    onSuccess: (nova) => {
      kesh.setQueryData<AttributeValueItem[]>(
        ['atribut-stoynosti', svoystvo.attributeId],
        (stari) => (stari ? [...stari, nova] : [nova]),
      );
      setIme('');
      setGreshka(null);
      onSazdadena(nova);
    },
    onError: (problem) => setGreshka(opishiGreshka(problem, 'Атрибутът го няма.')),
  });

  function sazday() {
    const chisto = ime.trim();

    if (chisto.length === 0 || zapis.isPending) {
      return;
    }

    zapis.mutate(chisto);
  }

  return (
    <div className="prod-atr__nova">
      <label className="sr" htmlFor={id}>
        Нова стойност за „{svoystvo.name}“
      </label>
      <input
        id={id}
        className="forma__vhod"
        type="text"
        maxLength={200}
        placeholder="Нова стойност"
        value={ime}
        onChange={(event) => setIme(event.target.value)}
        onKeyDown={(event) => {
          // Иначе Enter натиска „Обновяване“ на страницата.
          if (event.key === 'Enter') {
            event.preventDefault();
            sazday();
          }
        }}
      />
      <button
        type="button"
        className="forma__but"
        disabled={ime.trim().length === 0 || zapis.isPending}
        onClick={sazday}
      >
        {zapis.isPending ? 'Създава…' : 'Създаване на стойност'}
      </button>

      {greshka && (
        <p className="forma__greshka" role="alert">
          {greshka}
        </p>
      )}
    </div>
  );
}

interface FormaZaNovProps {
  /** Пълен успех → ред с попълване; частичен (`izbor === null`) → само редът. */
  onDobaven: (red: ProductSpecItem, izbor: Izbor | null) => void;
  onZatvori: () => void;
}

/**
 * „Добавяне на нов“ (И6, Р217): създава ГЛОБАЛЕН атрибут — ос и филтър са
 * изключени (те искат помощен текст и се включват от екрана „Атрибути“) — и
 * го попълва на продукта. „Частен за продукта“ атрибут няма (Р43).
 */
function FormaZaNov({ onDobaven, onZatvori }: FormaZaNovProps) {
  const kesh = useQueryClient();
  const id = useId();

  const [ime, setIme] = useState('');
  const [vid, setVid] = useState('MultiSelect');
  const [stoynosti, setStoynosti] = useState('');
  const [edinica, setEdinica] = useState('');
  const [greshki, setGreshki] = useState<{ ime?: string; stoynosti?: string; obshta?: string }>(
    {},
  );
  const [zapisva, setZapisva] = useState(false);

  // `isPending` идва с едно рисуване по-късно и двоен клик го изпреварва.
  const patuva = useRef(false);

  const rechnikov = vidSpored(vid)?.rechnik ?? false;

  async function sazday() {
    if (patuva.current) {
      return;
    }

    const chistoIme = ime.trim();
    const surova = stoynosti.trim();
    const predi: typeof greshki = {};

    if (chistoIme.length === 0) {
      predi.ime = 'Напиши име на атрибута.';
    }

    // Проверката е ПРЕДИ заявката: число с букви не бива да създаде атрибут,
    // който после не може да се попълни (Р36).
    if (vid === 'Number' && surova.length > 0 && !/^\d+(\.\d+)?$/.test(surova)) {
      predi.stoynosti = 'Само числото, например 139. Мерната единица е отделно поле.';
    }

    if (predi.ime || predi.stoynosti) {
      setGreshki(predi);

      return;
    }

    patuva.current = true;
    setZapisva(true);
    setGreshki({});

    let atribut: AttributeDetail;

    try {
      // Адресът го прави сървърът; групата, осите, филтърът и помощният текст
      // се оставят за екрана „Атрибути“ (Р217).
      atribut = await sazdayAtribut({
        attributeGroupId: null,
        name: chistoIme,
        slug: null,
        inputKind: vid,
        isVariantAxis: false,
        isFilterable: false,
        helpText: null,
        unit: vid === 'Number' && edinica.trim() !== '' ? edinica.trim() : null,
        isActive: true,
      });
    } catch (problem) {
      // Зает адрес и роднините му застават под „Име“ — нищо не е създадено.
      const poPoleta = greshkiPoPoleta(problem);

      setGreshki({
        ime: poPoleta['name'] ?? poPoleta['slug']
          ?? opishiGreshka(problem, 'Атрибутът не се създаде.'),
        obshta: poPoleta['unit'],
      });
      patuva.current = false;
      setZapisva(false);

      return;
    }

    // Стойностите: подрязани, празните се изпускат, дублите веднъж.
    const chasti = rechnikov
      ? [...new Set(stoynosti.split('|').map((chast) => chast.trim()).filter(Boolean))]
      : [];

    const sazdadeni: AttributeValueItem[] = [];
    let padnala: unknown = null;

    for (const chast of chasti) {
      try {
        sazdadeni.push(
          await sazdayStoynost(atribut.id, {
            name: chast,
            shortLabel: null,
            slug: null,
            swatchHex: null,
            swatchHex2: null,
            swatchMediaAssetId: null,
            description: null,
            isActive: true,
          }),
        );
      } catch (problem) {
        // Спира се дотук, без повторен опит: създаденото е вече в речника и
        // стои видимо в реда.
        padnala = problem;

        break;
      }
    }

    kesh.setQueryData(['atribut-stoynosti', atribut.id], sazdadeni);

    const red: ProductSpecItem = {
      attributeId: atribut.id,
      name: atribut.name,
      slug: atribut.slug,
      inputKind: atribut.inputKind,
      unit: atribut.unit,
      attributeGroupId: atribut.attributeGroupId,
      groupName: atribut.groupName,
      groupSortOrder: Number.MAX_SAFE_INTEGER,
      sortOrder: atribut.sortOrder,
      inCategorySet: false,
      isHighlight: false,
      values: [],
    };

    if (padnala) {
      onDobaven(red, null);
      setGreshki({ stoynosti: opishiGreshka(padnala, 'Стойността не се създаде.') });
      patuva.current = false;
      setZapisva(false);

      return;
    }

    // Попълването на продукта: много от списък — всички; списък и мостра —
    // първата; текст и число — написаното; „да/не“ — нищо (от контрола после).
    let izbor: Izbor | null = null;

    if (vid === 'MultiSelect' && sazdadeni.length > 0) {
      izbor = { valueIds: sazdadeni.map((stoynost) => stoynost.id), rawValue: '', akcent: false };
    } else if (rechnikov && sazdadeni[0]) {
      izbor = { valueIds: [sazdadeni[0].id], rawValue: '', akcent: false };
    } else if ((vid === 'Text' || vid === 'Number') && surova.length > 0) {
      izbor = { valueIds: [], rawValue: surova, akcent: false };
    }

    onDobaven(red, izbor);
    onZatvori();
    patuva.current = false;
    setZapisva(false);
  }

  return (
    <form
      className="prod-atr__nov"
      aria-label="Добавяне на нов атрибут"
      onSubmit={(event) => {
        event.preventDefault();
        void sazday();
      }}
    >
      <div className="prod-atr__nov-pole">
        <label className="forma__etiket" htmlFor={`${id}-ime`}>
          Име
        </label>
        <input
          id={`${id}-ime`}
          className="forma__vhod"
          type="text"
          maxLength={200}
          value={ime}
          aria-invalid={greshki.ime ? true : undefined}
          aria-describedby={greshki.ime ? `${id}-ime-greshka` : undefined}
          onChange={(event) => setIme(event.target.value)}
        />
        {greshki.ime && (
          <p className="forma__greshka" id={`${id}-ime-greshka`}>
            {greshki.ime}
          </p>
        )}
      </div>

      <div className="prod-atr__nov-pole">
        <label className="forma__etiket" htmlFor={`${id}-vid`}>
          Вид
        </label>
        <select
          id={`${id}-vid`}
          className="forma__vhod"
          value={vid}
          onChange={(event) => setVid(event.target.value)}
        >
          {VIDOVE.map((red) => (
            <option key={red.kod} value={red.kod}>
              {red.etiket}
            </option>
          ))}
        </select>
      </div>

      {vid !== 'Boolean' && (
        <div className="prod-atr__nov-pole">
          <label className="forma__etiket" htmlFor={`${id}-stoynosti`}>
            {rechnikov ? 'Стойности' : 'Стойност'}
          </label>
          <input
            id={`${id}-stoynosti`}
            className="forma__vhod"
            type="text"
            maxLength={400}
            placeholder={rechnikov ? 'Разделяй с |' : undefined}
            inputMode={vid === 'Number' ? 'decimal' : undefined}
            value={stoynosti}
            aria-invalid={greshki.stoynosti ? true : undefined}
            aria-describedby={greshki.stoynosti ? `${id}-stoynosti-greshka` : undefined}
            onChange={(event) => setStoynosti(event.target.value)}
          />
          {greshki.stoynosti && (
            <p className="forma__greshka" id={`${id}-stoynosti-greshka`}>
              {greshki.stoynosti}
            </p>
          )}
        </div>
      )}

      {vid === 'Boolean' && (
        <p className="forma__podskazka prod-atr__nov-pole--shirok">
          При „да/не“ стойността се попълва от контрола на реда след създаването.
        </p>
      )}

      {vid === 'Number' && (
        <div className="prod-atr__nov-pole">
          <label className="forma__etiket" htmlFor={`${id}-edinica`}>
            Мерна единица
          </label>
          <input
            id={`${id}-edinica`}
            className="forma__vhod"
            type="text"
            maxLength={16}
            placeholder="мм, г, мл…"
            value={edinica}
            onChange={(event) => setEdinica(event.target.value)}
          />
        </div>
      )}

      {greshki.obshta && (
        <p className="forma__greshka prod-atr__nov-pole--shirok" role="alert">
          {greshki.obshta}
        </p>
      )}

      <div className="prod-atr__nov-butoni">
        <button type="submit" className="forma__but forma__but--glaven" disabled={zapisva}>
          {zapisva ? 'Създава…' : 'Добави'}
        </button>
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Отказ
        </button>
      </div>
    </form>
  );
}
