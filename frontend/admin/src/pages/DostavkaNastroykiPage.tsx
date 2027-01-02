import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { useLocation } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { evro } from '@shared/pari';

import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  iztriyKlas,
  iztriyMetodNaDostavka,
  iztriyNachinNaPlashtane,
  sazdayKlas,
  sazdayMetodNaDostavka,
  sazdayNachinNaPlashtane,
  vzemiKlasove,
  vzemiMetodiNaDostavka,
  vzemiNachiniNaPlashtane,
  zapishiKlas,
  zapishiMetodNaDostavka,
  zapishiNachinNaPlashtane,
} from '../api/magazin';
import type {
  PaymentMethod,
  PaymentMethodInput,
  ShippingClass,
  ShippingClassInput,
  ShippingMethod,
  ShippingMethodInput,
} from '../api/magazin';
import { Pole } from '../components/Pole';
import { Vapros } from '../components/Vapros';
import {
  PREVOZVACHI,
  REDAT_NA_KLASA,
  REDAT_NA_METODA,
  REDAT_NA_PLASHTANETO,
  TEKST,
  VGRADENI_DOSTAVKA,
  VGRADENI_PLASHTANE,
  eposledenVklyuchen,
  greshkiNaKlasa,
  greshkiNaMetoda,
  greshkiNaPlashtaneto,
  iskaOfisPoKod,
  klasVPoleta,
  klasZaZapis,
  metodVPoleta,
  metodZaZapis,
  normaliziraiKod,
  plashtaneVPoleta,
  plashtaneZaZapis,
  slednaPodredba,
} from '../dostavkaNastroykiVPole';
import type {
  GreshkiNaKlasa,
  GreshkiNaMetoda,
  GreshkiNaPlashtaneto,
  KlasVPoleta,
  MetodVPoleta,
  PlashtaneVPoleta,
} from '../dostavkaNastroykiVPole';

// ДВА чужди листа, и двата нарочно.
//
// `Pole` рисува `forma__pole`, `forma__etiket` и `forma__vhod`, а те живеят в
// листа на шаблона `FormPage` — екран, който този тук НЕ ползва, защото има
// две таблици, а не едно дърво от полета. Без този внос полетата в диалозите
// излизат голи: етикет вляво, вход с ширина по подразбиране.
//
// `TaksonomiyaForma.css` носи `taks-forma__dialog` — конвенцията на панела за
// диалог с полета. Същата, която ползват атрибутите, марките, таговете и
// пренасочванията.
//
// Това се намери с ОЧИ, не с тест: екранът отваряше диалога, записваше и
// минаваше всички проверки, а изглеждаше счупен. Същият пропуск се оказа и в
// `PrenasochvaniyaPage`, където стои от Етап 6 — невидим, защото човек обикновено
// идва там от друг екран, който вече е заредил листа.
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';

import './Nastroyki.css';

/** Какво чака потвърждение: изтриване или запис, който изключва последния включен. */
type Vapros_ =
  | { vid: 'iztriy-metod'; metod: ShippingMethod }
  | { vid: 'iztriy-plashtane'; nachin: PaymentMethod }
  | { vid: 'iztriy-klas'; klas: ShippingClass }
  | { vid: 'izklyuchi-metod'; id: string | null; telo: ShippingMethodInput }
  | { vid: 'izklyuchi-plashtane'; id: string | null; telo: PaymentMethodInput };

/**
 * Доставка и плащане (Етап 11, задача „Доставка“).
 *
 * Един екран за двете, не два: търговецът ги пипа заедно — включването на нов
 * метод на доставка почти винаги идва с въпроса „а как се плаща за него“. Два
 * екрана биха значели две обиколки през менюто за едно решение.
 */
export function DostavkaNastroykiPage() {
  const opashka = useQueryClient();

  const metodi = useQuery({
    queryKey: ['metodi-dostavka'],
    queryFn: vzemiMetodiNaDostavka,
  });

  const plashtaniya = useQuery({
    queryKey: ['nachini-plashtane'],
    queryFn: vzemiNachiniNaPlashtane,
  });

  // Ключът е общ с менюто в продукта: записан клас там се вижда веднага.
  const klasove = useQuery({
    queryKey: ['klasove-dostavka'],
    queryFn: vzemiKlasove,
  });

  // „Управление на класовете“ от продукта води тук с `#klasove`; рутерът не
  // превърта сам, а частта е под двете таблици.
  const mesto = useLocation();
  const zaredeno = !klasove.isPending && metodi.data !== undefined && plashtaniya.data !== undefined;

  useEffect(() => {
    if (mesto.hash === '#klasove' && zaredeno) {
      document.getElementById('klasove')?.scrollIntoView();
    }
  }, [mesto.hash, zaredeno]);

  const [problem, setProblem] = useState<string | null>(null);

  // Отказът за клас стои в неговата част — до таблицата, от която е натиснат
  // „Изтрий“, а не над методите.
  const [problemKlas, setProblemKlas] = useState<string | null>(null);
  const [redaktiran, setRedaktiran] = useState<ShippingMethod | 'nov' | null>(null);
  const [redaktiranoPlashtane, setRedaktiranoPlashtane] = useState<PaymentMethod | 'nov' | null>(
    null,
  );
  const [vapros, setVapros] = useState<Vapros_ | null>(null);
  const [redaktiranKlas, setRedaktiranKlas] = useState<ShippingClass | 'nov' | null>(null);

  const zapisNaKlas = useMutation({
    mutationFn: ({ id, telo }: { id: string | null; telo: ShippingClassInput }) =>
      id === null ? sazdayKlas(telo) : zapishiKlas(id, telo),
    onSuccess: () => {
      setRedaktiranKlas(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['klasove-dostavka'] });
    },
  });

  const iztrivaneNaKlas = useMutation({
    mutationFn: (id: string) => iztriyKlas(id),
    onSuccess: () => {
      setVapros(null);
      setProblemKlas(null);
      void opashka.invalidateQueries({ queryKey: ['klasove-dostavka'] });
    },
    // „Класът е на 12 продукта. Първо им избери друг.“ — текстът е на сървъра.
    onError: (greshka) => {
      setVapros(null);
      setProblemKlas(opishiGreshka(greshka));
    },
  });

  const zapisNaMetod = useMutation({
    mutationFn: ({ id, telo }: { id: string | null; telo: ShippingMethodInput }) =>
      id === null ? sazdayMetodNaDostavka(telo) : zapishiMetodNaDostavka(id, telo),
    onSuccess: () => {
      setRedaktiran(null);
      setVapros(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['metodi-dostavka'] });
    },
    // Отказът остава В ДИАЛОГА (НП2): там е въведеното, а страницата е зад
    // модалния прозорец и съобщението там не се вижда.
    onError: () => setVapros(null),
  });

  const iztrivaneNaMetod = useMutation({
    mutationFn: (id: string) => iztriyMetodNaDostavka(id),
    onSuccess: () => {
      setVapros(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['metodi-dostavka'] });
    },
    onError: (greshka) => {
      setVapros(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const zapisNaPlashtane = useMutation({
    mutationFn: ({ id, telo }: { id: string | null; telo: PaymentMethodInput }) =>
      id === null ? sazdayNachinNaPlashtane(telo) : zapishiNachinNaPlashtane(id, telo),
    onSuccess: () => {
      setRedaktiranoPlashtane(null);
      setVapros(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['nachini-plashtane'] });
    },
    onError: () => setVapros(null),
  });

  const iztrivaneNaPlashtane = useMutation({
    mutationFn: (id: string) => iztriyNachinNaPlashtane(id),
    onSuccess: () => {
      setVapros(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['nachini-plashtane'] });
    },
    onError: (greshka) => {
      setVapros(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  // Класовете се четат отделно: ако само те не дойдат, методите и плащанията
  // пак се редактират, а частта за класовете казва своето.
  if (metodi.isPending || plashtaniya.isPending) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (metodi.error || plashtaniya.error) {
    return (
      <p className="taks-forma__problem" role="alert">
        {opishiGreshka(metodi.error ?? plashtaniya.error)}
      </p>
    );
  }

  const spisakMetodi = metodi.data ?? [];
  const spisakPlashtaniya = plashtaniya.data ?? [];
  const spisakKlasove = klasove.data ?? [];

  /** Изключва ли записът последния включен ред — тогава първо се пита. */
  function izklyuchvaPosledniya(
    spisak: readonly { id: string; isActive: boolean }[],
    id: string | null,
    shteEVklyuchen: boolean,
  ): boolean {
    return !shteEVklyuchen && id !== null && eposledenVklyuchen(spisak, id);
  }

  function zapishiMetod(id: string | null, telo: ShippingMethodInput) {
    if (izklyuchvaPosledniya(spisakMetodi, id, telo.isActive)) {
      setVapros({ vid: 'izklyuchi-metod', id, telo });
      return;
    }

    zapisNaMetod.mutate({ id, telo });
  }

  function zapishiPlashtane(id: string | null, telo: PaymentMethodInput) {
    if (izklyuchvaPosledniya(spisakPlashtaniya, id, telo.isActive)) {
      setVapros({ vid: 'izklyuchi-plashtane', id, telo });
      return;
    }

    zapisNaPlashtane.mutate({ id, telo });
  }

  return (
    <section>
      <h1 style={{ fontSize: 26, marginBottom: 8 }}>Доставка и плащане</h1>

      <p style={{ color: 'var(--ink2)', fontSize: 14, maxWidth: 680 }}>
        Методите, които клиентът вижда на втората стъпка от поръчката. Срокът се
        изписва като конкретна дата: тя се изчислява от работните дни, официалните
        празници и часа на приключване.
      </p>

      {problem && (
        <p className="taks-forma__problem" role="alert" style={{ marginTop: 14 }}>
          {problem}
        </p>
      )}

      <h2 className="nastr__podglava">Методи на доставка</h2>

      <table className="nastr__tablica">
        <thead>
          <tr>
            <th>Име</th>
            <th>Код</th>
            <th>Цена</th>
            <th>Безплатна над</th>
            <th>Срок</th>
            <th>Офис</th>
            <th>Подредба</th>
            <th>Състояние</th>
            <th aria-label="Действия" />
          </tr>
        </thead>
        <tbody>
          {spisakMetodi.map((metod) => (
            <tr key={metod.id}>
              <td>
                <strong>{metod.name}</strong>
                {metod.description && <div className="nastr__dreben">{metod.description}</div>}
              </td>
              <td><code>{metod.code}</code></td>
              <td>{metod.price === 0 ? 'безплатна' : evro(metod.price)}</td>
              <td>
                {metod.freeOver === null
                  ? <span className="nastr__dreben">общия праг</span>
                  : metod.freeOver === 0
                    ? 'винаги'
                    : evro(metod.freeOver)}
              </td>
              <td>
                {metod.leadTimeDaysMin === metod.leadTimeDaysMax
                  ? `${metod.leadTimeDaysMin} р.д.`
                  : `${metod.leadTimeDaysMin}–${metod.leadTimeDaysMax} р.д.`}
              </td>
              <td>{metod.requiresOffice ? 'да' : '—'}</td>
              <td>{metod.sortOrder}</td>
              <td>{metod.isActive ? 'включен' : 'изключен'}</td>
              <td className="nastr__deystviya">
                <button type="button" onClick={() => setRedaktiran(metod)}>
                  Промени
                </button>
                <button
                  type="button"
                  className="nastr__opasno-but"
                  onClick={() => setVapros({ vid: 'iztriy-metod', metod })}
                >
                  Изтрий
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <button type="button" className="nastr__dobavi" onClick={() => setRedaktiran('nov')}>
        + Нов метод
      </button>

      <h2 className="nastr__podglava">Начини на плащане</h2>

      <table className="nastr__tablica">
        <thead>
          <tr>
            <th>Име</th>
            <th>Код</th>
            <th>Подредба</th>
            <th>Състояние</th>
            <th aria-label="Действия" />
          </tr>
        </thead>
        <tbody>
          {spisakPlashtaniya.map((nachin) => (
            <tr key={nachin.id}>
              <td>
                <strong>{nachin.name}</strong>
                {nachin.description && <div className="nastr__dreben">{nachin.description}</div>}
              </td>
              <td><code>{nachin.code}</code></td>
              <td>{nachin.sortOrder}</td>
              <td>{nachin.isActive ? 'включен' : 'изключен'}</td>
              <td className="nastr__deystviya">
                <button type="button" onClick={() => setRedaktiranoPlashtane(nachin)}>
                  Промени
                </button>
                <button
                  type="button"
                  className="nastr__opasno-but"
                  onClick={() => setVapros({ vid: 'iztriy-plashtane', nachin })}
                >
                  Изтрий
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <button
        type="button"
        className="nastr__dobavi"
        onClick={() => setRedaktiranoPlashtane('nov')}
      >
        + Нов начин
      </button>

      <h2 className="nastr__podglava" id="klasove">
        Класове за доставка
      </h2>

      <p className="forma__podskazka" style={{ maxWidth: 680 }}>
        Надбавка към цената на доставката за група продукти, например „Чупливо“. Поръчката
        плаща една надбавка — най-високата сред продуктите в нея. При безплатна доставка
        надбавка няма.
      </p>

      {problemKlas && (
        <p className="taks-forma__problem" role="alert">
          {problemKlas}
        </p>
      )}

      {klasove.isPending ? (
        <p className="nastr__dreben">Зареждане…</p>
      ) : klasove.error ? (
        <p className="taks-forma__problem" role="alert">
          {opishiGreshka(klasove.error)}{' '}
          <button type="button" className="nastr__dobavi" onClick={() => void klasove.refetch()}>
            Опитай пак
          </button>
        </p>
      ) : spisakKlasove.length === 0 ? (
        <p className="nastr__dreben">Още няма класове: всички продукти се доставят по цените на методите.</p>
      ) : (
        <table className="nastr__tablica">
          <thead>
            <tr>
              <th>Име</th>
              <th>Надбавка</th>
              <th>Продукти</th>
              <th>Подредба</th>
              <th aria-label="Действия" />
            </tr>
          </thead>
          <tbody>
            {spisakKlasove.map((klas) => (
              <tr key={klas.id}>
                <td>
                  <strong>{klas.name}</strong>
                  {klas.description && <div className="nastr__dreben">{klas.description}</div>}
                </td>
                <td>{klas.surcharge === 0 ? 'без надбавка' : `+${evro(klas.surcharge)}`}</td>
                <td>{klas.productCount}</td>
                <td>{klas.sortOrder}</td>
                <td className="nastr__deystviya">
                  <button type="button" onClick={() => setRedaktiranKlas(klas)}>
                    Редактирай
                  </button>
                  <button
                    type="button"
                    className="nastr__opasno-but"
                    onClick={() => setVapros({ vid: 'iztriy-klas', klas })}
                  >
                    Изтрий
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      <button type="button" className="nastr__dobavi" onClick={() => setRedaktiranKlas('nov')}>
        + Нов клас
      </button>

      <p className="forma__podskazka" style={{ marginTop: 18, maxWidth: 680 }}>
        Офисът клиентът избира от картата на куриера (Спиди или Еконт). Локалният списък с
        офиси е резервен — за случая, в който картата не отговаря, — и няма екран.
      </p>

      {redaktiranKlas !== null && (
        <KlasDialog
          klas={redaktiranKlas === 'nov' ? null : redaktiranKlas}
          podredbaNaNov={slednaPodredba(spisakKlasove)}
          zapazva={zapisNaKlas.isPending}
          otkaz={zapisNaKlas.error}
          onOtkaz={() => {
            zapisNaKlas.reset();
            setRedaktiranKlas(null);
          }}
          onZapis={(telo) =>
            zapisNaKlas.mutate({ id: redaktiranKlas === 'nov' ? null : redaktiranKlas.id, telo })
          }
        />
      )}

      {redaktiran !== null && (
        <MetodDialog
          metod={redaktiran === 'nov' ? null : redaktiran}
          podredbaNaNov={slednaPodredba(spisakMetodi)}
          zapazva={zapisNaMetod.isPending}
          otkaz={zapisNaMetod.error}
          onOtkaz={() => {
            zapisNaMetod.reset();
            setRedaktiran(null);
          }}
          onZapis={(telo) => zapishiMetod(redaktiran === 'nov' ? null : redaktiran.id, telo)}
        />
      )}

      {redaktiranoPlashtane !== null && (
        <PlashtaneDialog
          nachin={redaktiranoPlashtane === 'nov' ? null : redaktiranoPlashtane}
          podredbaNaNov={slednaPodredba(spisakPlashtaniya)}
          zapazva={zapisNaPlashtane.isPending}
          otkaz={zapisNaPlashtane.error}
          onOtkaz={() => {
            zapisNaPlashtane.reset();
            setRedaktiranoPlashtane(null);
          }}
          onZapis={(telo) =>
            zapishiPlashtane(redaktiranoPlashtane === 'nov' ? null : redaktiranoPlashtane.id, telo)
          }
        />
      )}

      {vapros !== null && (
        <Vapros
          {...tekstNaVaprosa(vapros, spisakMetodi, spisakPlashtaniya)}
          busy={
            zapisNaMetod.isPending
            || zapisNaPlashtane.isPending
            || iztrivaneNaMetod.isPending
            || iztrivaneNaPlashtane.isPending
            || iztrivaneNaKlas.isPending
          }
          onClose={() => setVapros(null)}
          onConfirm={() => {
            switch (vapros.vid) {
              case 'iztriy-metod':
                iztrivaneNaMetod.mutate(vapros.metod.id);
                break;
              case 'iztriy-plashtane':
                iztrivaneNaPlashtane.mutate(vapros.nachin.id);
                break;
              case 'iztriy-klas':
                iztrivaneNaKlas.mutate(vapros.klas.id);
                break;
              case 'izklyuchi-metod':
                zapisNaMetod.mutate({ id: vapros.id, telo: vapros.telo });
                break;
              case 'izklyuchi-plashtane':
                zapisNaPlashtane.mutate({ id: vapros.id, telo: vapros.telo });
                break;
            }
          }}
        />
      )}
    </section>
  );
}

/**
 * Текстът на въпроса. Името е вътре (НП3): „Да изтрия ли метода?“ без име
 * праща човека да проверява кой ред е натиснал.
 */
function tekstNaVaprosa(
  vapros: Vapros_,
  metodi: readonly ShippingMethod[],
  plashtaniya: readonly PaymentMethod[],
): { title: string; text: string; confirmLabel: string } {
  switch (vapros.vid) {
    case 'iztriy-metod': {
      const posleden = eposledenVklyuchen(metodi, vapros.metod.id);

      return {
        title: 'Изтриване на метод',
        text: `Да изтрия ли „${vapros.metod.name}“? Това не се връща.${posleden ? ` ${TEKST.posledenVklyuchen}` : ''}`,
        confirmLabel: 'Изтрий',
      };
    }
    case 'iztriy-plashtane': {
      const posleden = eposledenVklyuchen(plashtaniya, vapros.nachin.id);

      return {
        title: 'Изтриване на начин на плащане',
        text: `Да изтрия ли „${vapros.nachin.name}“? Това не се връща.${posleden ? ` ${TEKST.posledenVklyuchen}` : ''}`,
        confirmLabel: 'Изтрий',
      };
    }
    case 'iztriy-klas':
      return {
        title: 'Изтриване на клас',
        text: `Да изтрия ли „${vapros.klas.name}“? Това не се връща.`,
        confirmLabel: 'Изтрий',
      };
    case 'izklyuchi-metod':
    case 'izklyuchi-plashtane':
      return {
        title: 'Изключване на последния включен',
        text: `${TEKST.posledenVklyuchen} Да запиша ли все пак?`,
        confirmLabel: 'Запиши',
      };
  }
}

/**
 * Отказът на сървъра в диалога: заетият или заключеният код — до кода,
 * правилото за офиса — до отметката, полевите грешки — по полетата,
 * останалото — отгоре.
 */
function otkazVDialoga(otkaz: unknown): { obsht: string | null; poPoleta: Record<string, string> } {
  if (otkaz === null || otkaz === undefined) {
    return { obsht: null, poPoleta: {} };
  }

  const poPoleta = greshkiPoPoleta(otkaz);

  if (otkaz instanceof ApiError) {
    if (otkaz.code?.endsWith('.code_taken') || otkaz.code?.endsWith('.code_locked')) {
      return { obsht: null, poPoleta: { ...poPoleta, code: otkaz.message } };
    }

    if (otkaz.code === 'shipping.office_rule') {
      return { obsht: null, poPoleta: { ...poPoleta, requiresOffice: otkaz.message } };
    }

    // Заето име на клас — до името, вътре в диалога.
    if (otkaz.code === 'shipping_class.name_taken') {
      return { obsht: null, poPoleta: { ...poPoleta, name: otkaz.message } };
    }
  }

  return {
    obsht: Object.keys(poPoleta).length > 0 ? 'Сървърът не прие записа. Виж полетата.' : opishiGreshka(otkaz),
    poPoleta,
  };
}

/** Фокус на първото грешно поле, в реда на екрана. */
function fokusirai(prefiks: string, redat: readonly string[], greshki: Record<string, string | undefined>) {
  const parvo = redat.find((pole) => greshki[pole]);

  if (parvo !== undefined) {
    document.getElementById(`${prefiks}-${parvo}`)?.focus();
  }
}

function MetodDialog({
  metod,
  podredbaNaNov,
  zapazva,
  otkaz,
  onZapis,
  onOtkaz,
}: {
  metod: ShippingMethod | null;
  podredbaNaNov: number;
  zapazva: boolean;
  otkaz: unknown;
  onZapis: (telo: ShippingMethodInput) => void;
  onOtkaz: () => void;
}) {
  const [poleta, setPoleta] = useState<MetodVPoleta>(() => metodVPoleta(metod, podredbaNaNov));
  const [pokazhi, setPokazhi] = useState(false);

  const dialogRef = useRef<HTMLDialogElement>(null);

  // `showModal()`, не `<div role="dialog">`: истинският `<dialog>` носи
  // фокус-капан, затваряне с Esc и `::backdrop` даром. Ръчният препис на
  // всяко от трите рано или късно изпуска едното.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const zaklyuchenKod = metod !== null && (VGRADENI_DOSTAVKA as readonly string[]).includes(metod.code);
  const zadadenOfis = iskaOfisPoKod(poleta.code);

  const proverka = greshkiNaMetoda(poleta);
  const sarvar = otkazVDialoga(otkaz);

  // Отказът на сървъра за поле (зает код, правилото за офиса) мести фокуса
  // там, както грешката от екрана: иначе той остава на бутона.
  useEffect(() => {
    if (otkaz !== null && otkaz !== undefined) {
      fokusirai('m', REDAT_NA_METODA, otkazVDialoga(otkaz).poPoleta);
    }
  }, [otkaz]);
  const greshki: GreshkiNaMetoda = { ...(pokazhi ? proverka : {}), ...sarvar.poPoleta };

  // Записаният превозвач, ако не е от списъка, остава избираем: иначе само
  // отварянето на диалога би го сменило.
  const prevozvachi = [...PREVOZVACHI] as string[];

  if (poleta.carrier !== '' && !prevozvachi.includes(poleta.carrier)) {
    prevozvachi.push(poleta.carrier);
  }

  function postavi(chast: Partial<MetodVPoleta>) {
    setPoleta((predi) => ({ ...predi, ...chast }));
  }

  function zapazi(sabitie: FormEvent) {
    sabitie.preventDefault();

    if (zapazva) {
      return;
    }

    setPokazhi(true);

    if (Object.keys(proverka).length > 0) {
      fokusirai('m', REDAT_NA_METODA, proverka);
      return;
    }

    onZapis(metodZaZapis(poleta));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={(sabitie) => {
        // Вложеният въпрос бълбука синтетично до тук; затваря се само своят.
        if (sabitie.target === sabitie.currentTarget) {
          onOtkaz();
        }
      }}
      aria-label={metod === null ? 'Нов метод на доставка' : 'Промяна на метод'}
    >
      <form onSubmit={zapazi} noValidate>
        <h2>{metod === null ? 'Нов метод на доставка' : metod.name}</h2>

        {sarvar.obsht && (
          <p className="taks-forma__problem" role="alert">
            {sarvar.obsht}
          </p>
        )}

        <Pole
          id="m-code"
          label="Код"
          required
          hint={
            zaklyuchenKod
              ? 'Кодът е заключен: по него работят правилата, доставчиците и писмата.'
              : 'Латински букви, цифри и тирета. По кода правилата познават метода: office, address, locker.'
          }
          error={greshki.code}
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.code}
              disabled={zaklyuchenKod}
              maxLength={60}
              onChange={(sabitie) => postavi({ code: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="m-name" label="Име" required error={greshki.name}>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.name}
              onChange={(sabitie) => postavi({ name: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole
          id="m-description"
          label="Ред под името"
          hint="„избираш го от картата на куриера“, „куриерът звъни преди това“."
          error={greshki.description}
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.description}
              onChange={(sabitie) => postavi({ description: sabitie.target.value })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole
            id="m-price"
            label="Цена (€)"
            required
            hint="Нула значи безплатна доставка."
            error={greshki.price}
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="decimal"
                autoComplete="off"
                value={poleta.price}
                onChange={(sabitie) => postavi({ price: sabitie.target.value })}
              />
            )}
          </Pole>

          <Pole
            id="m-freeOver"
            label="Безплатна над (€)"
            hint="Празно: ползва общия праг. Нула: винаги безплатна."
            error={greshki.freeOver}
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="decimal"
                autoComplete="off"
                value={poleta.freeOver}
                onChange={(sabitie) => postavi({ freeOver: sabitie.target.value })}
              />
            )}
          </Pole>
        </div>

        <Pole
          id="m-courierCost"
          label="Плащаш на куриера (€)"
          hint="По избор — за „Анализи → Печалба“; клиентът не го вижда. Без ДДС. Ако фирмата не е регистрирана по ДДС, пиши цената с ДДС: толкова ти струва."
          error={greshki.courierCost}
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              type="text"
              inputMode="decimal"
              autoComplete="off"
              value={poleta.courierCost}
              onChange={(sabitie) => postavi({ courierCost: sabitie.target.value })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole
            id="m-leadTimeDaysMin"
            label="Срок, най-малко (работни дни)"
            error={greshki.leadTimeDaysMin}
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                value={poleta.leadTimeDaysMin}
                onChange={(sabitie) => postavi({ leadTimeDaysMin: sabitie.target.value })}
              />
            )}
          </Pole>

          <Pole id="m-leadTimeDaysMax" label="Срок, най-много" error={greshki.leadTimeDaysMax}>
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                value={poleta.leadTimeDaysMax}
                onChange={(sabitie) => postavi({ leadTimeDaysMax: sabitie.target.value })}
              />
            )}
          </Pole>
        </div>

        <div className="forma__dve">
          <Pole
            id="m-carrier"
            label="Превозвач"
            hint="С превозвач клиентът вижда само неговите офиси."
            error={greshki.carrier}
          >
            {(pole) => (
              <select
                {...pole}
                className="forma__vhod"
                value={poleta.carrier}
                onChange={(sabitie) => postavi({ carrier: sabitie.target.value })}
              >
                <option value="">Без превозвач</option>
                {prevozvachi.map((ime) => (
                  <option key={ime} value={ime}>
                    {ime}
                  </option>
                ))}
              </select>
            )}
          </Pole>

          <Pole
            id="m-sortOrder"
            label="Подредба"
            hint={TEKST.podredbaPodskazka}
            error={greshki.sortOrder}
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                value={poleta.sortOrder}
                onChange={(sabitie) => postavi({ sortOrder: sabitie.target.value })}
              />
            )}
          </Pole>
        </div>

        <label className="forma__kutiyka">
          <input
            id="m-requiresOffice"
            type="checkbox"
            checked={zadadenOfis ?? poleta.requiresOffice}
            disabled={zadadenOfis !== null}
            aria-describedby="m-requiresOffice-podskazka"
            onChange={(sabitie) => postavi({ requiresOffice: sabitie.target.checked })}
          />
          Иска избран офис
        </label>
        <p className="forma__podskazka" id="m-requiresOffice-podskazka">
          {zadadenOfis === true
            ? `Кодът „${normaliziraiKod(poleta.code)}“ винаги иска офис: по него витрината предлага ${
                normaliziraiKod(poleta.code) === 'locker' ? 'автомати' : 'гишета'
              }.`
            : zadadenOfis === false
              ? 'Доставката до адрес не иска офис.'
              : 'Методът с офис предлага гишета и автомати; с превозвач — само неговите.'}
        </p>
        {greshki.requiresOffice && <p className="forma__greshka">{greshki.requiresOffice}</p>}

        <label className="forma__kutiyka">
          <input
            type="checkbox"
            checked={poleta.isActive}
            onChange={(sabitie) => postavi({ isActive: sabitie.target.checked })}
          />
          Включен
        </label>

        <div className="taks-forma__dialog-butoni">
          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
          <button type="submit" className="forma__but forma__but--glaven" disabled={zapazva}>
            {zapazva ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </form>
    </dialog>
  );
}

function PlashtaneDialog({
  nachin,
  podredbaNaNov,
  zapazva,
  otkaz,
  onZapis,
  onOtkaz,
}: {
  nachin: PaymentMethod | null;
  podredbaNaNov: number;
  zapazva: boolean;
  otkaz: unknown;
  onZapis: (telo: PaymentMethodInput) => void;
  onOtkaz: () => void;
}) {
  const [poleta, setPoleta] = useState<PlashtaneVPoleta>(() => plashtaneVPoleta(nachin, podredbaNaNov));
  const [pokazhi, setPokazhi] = useState(false);

  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const zaklyuchenKod = nachin !== null && (VGRADENI_PLASHTANE as readonly string[]).includes(nachin.code);

  const proverka = greshkiNaPlashtaneto(poleta);
  const sarvar = otkazVDialoga(otkaz);

  useEffect(() => {
    if (otkaz !== null && otkaz !== undefined) {
      fokusirai('p', REDAT_NA_PLASHTANETO, otkazVDialoga(otkaz).poPoleta);
    }
  }, [otkaz]);
  const greshki: GreshkiNaPlashtaneto = { ...(pokazhi ? proverka : {}), ...sarvar.poPoleta };

  function postavi(chast: Partial<PlashtaneVPoleta>) {
    setPoleta((predi) => ({ ...predi, ...chast }));
  }

  function zapazi(sabitie: FormEvent) {
    sabitie.preventDefault();

    if (zapazva) {
      return;
    }

    setPokazhi(true);

    if (Object.keys(proverka).length > 0) {
      fokusirai('p', REDAT_NA_PLASHTANETO, proverka);
      return;
    }

    onZapis(plashtaneZaZapis(poleta));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={(sabitie) => {
        if (sabitie.target === sabitie.currentTarget) {
          onOtkaz();
        }
      }}
      aria-label={nachin === null ? 'Нов начин на плащане' : 'Промяна на начин'}
    >
      <form onSubmit={zapazi} noValidate>
        <h2>{nachin === null ? 'Нов начин на плащане' : nachin.name}</h2>

        {sarvar.obsht && (
          <p className="taks-forma__problem" role="alert">
            {sarvar.obsht}
          </p>
        )}

        <Pole
          id="p-code"
          label="Код"
          required
          hint={
            zaklyuchenKod
              ? 'Кодът е заключен: по него работят правилата, доставчиците и писмата.'
              : 'Латински букви, цифри и тирета. Вградените са cod, bank и card.'
          }
          error={greshki.code}
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.code}
              disabled={zaklyuchenKod}
              maxLength={60}
              onChange={(sabitie) => postavi({ code: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="p-name" label="Име" required error={greshki.name}>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.name}
              onChange={(sabitie) => postavi({ name: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="p-description" label="Ред под името" error={greshki.description}>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.description}
              onChange={(sabitie) => postavi({ description: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole
          id="p-sortOrder"
          label="Подредба"
          hint="По-малкото е по-напред. Първият възможен начин е избран по подразбиране за клиента."
          error={greshki.sortOrder}
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              type="text"
              inputMode="numeric"
              autoComplete="off"
              value={poleta.sortOrder}
              onChange={(sabitie) => postavi({ sortOrder: sabitie.target.value })}
            />
          )}
        </Pole>

        <p className="forma__podskazka">
          Начинът на плащане е без надценка: страницата обещава „без такси след
          този екран“.
        </p>

        <label className="forma__kutiyka">
          <input
            type="checkbox"
            checked={poleta.isActive}
            onChange={(sabitie) => postavi({ isActive: sabitie.target.checked })}
          />
          Включен
        </label>

        <div className="taks-forma__dialog-butoni">
          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
          <button type="submit" className="forma__but forma__but--glaven" disabled={zapazva}>
            {zapazva ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </form>
    </dialog>
  );
}

/** Диалогът на класа: грешките остават вътре в него, както при другите два. */
function KlasDialog({
  klas,
  podredbaNaNov,
  zapazva,
  otkaz,
  onZapis,
  onOtkaz,
}: {
  klas: ShippingClass | null;
  podredbaNaNov: number;
  zapazva: boolean;
  otkaz: unknown;
  onZapis: (telo: ShippingClassInput) => void;
  onOtkaz: () => void;
}) {
  const [poleta, setPoleta] = useState<KlasVPoleta>(() => klasVPoleta(klas, podredbaNaNov));
  const [pokazhi, setPokazhi] = useState(false);
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const proverka = greshkiNaKlasa(poleta);
  const sarvar = otkazVDialoga(otkaz);

  useEffect(() => {
    if (otkaz !== null && otkaz !== undefined) {
      fokusirai('k', REDAT_NA_KLASA, otkazVDialoga(otkaz).poPoleta);
    }
  }, [otkaz]);

  const greshki: GreshkiNaKlasa = { ...(pokazhi ? proverka : {}), ...sarvar.poPoleta };

  function postavi(chast: Partial<KlasVPoleta>) {
    setPoleta((predi) => ({ ...predi, ...chast }));
  }

  function zapazi(sabitie: FormEvent) {
    sabitie.preventDefault();

    if (zapazva) {
      return;
    }

    setPokazhi(true);

    if (Object.keys(proverka).length > 0) {
      fokusirai('k', REDAT_NA_KLASA, proverka);
      return;
    }

    onZapis(klasZaZapis(poleta));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={(sabitie) => {
        if (sabitie.target === sabitie.currentTarget) {
          onOtkaz();
        }
      }}
      aria-label={klas === null ? 'Нов клас за доставка' : 'Промяна на клас за доставка'}
    >
      <form onSubmit={zapazi} noValidate>
        <h2>{klas === null ? 'Нов клас за доставка' : klas.name}</h2>

        {sarvar.obsht && (
          <p className="taks-forma__problem" role="alert">
            {sarvar.obsht}
          </p>
        )}

        <Pole id="k-name" label="Име" required hint="Вижда го и клиентът: „вкл. 1,50 € за „Чупливо““." error={greshki.name}>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.name}
              maxLength={80}
              onChange={(sabitie) => postavi({ name: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="k-description" label="Описание" hint="За кои продукти е. Вижда се само тук." error={greshki.description}>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={poleta.description}
              onChange={(sabitie) => postavi({ description: sabitie.target.value })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole
            id="k-surcharge"
            label="Надбавка (€)"
            required
            hint="Крайна сума, като цените на методите. Нула значи без надбавка."
            error={greshki.surcharge}
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="decimal"
                autoComplete="off"
                value={poleta.surcharge}
                onChange={(sabitie) => postavi({ surcharge: sabitie.target.value })}
              />
            )}
          </Pole>

          <Pole id="k-sortOrder" label="Подредба" hint="По-малкото е по-напред в менюто на продукта." error={greshki.sortOrder}>
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                value={poleta.sortOrder}
                onChange={(sabitie) => postavi({ sortOrder: sabitie.target.value })}
              />
            )}
          </Pole>
        </div>

        <div className="taks-forma__dialog-butoni">
          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
          <button type="submit" className="forma__but forma__but--glaven" disabled={zapazva}>
            {zapazva ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </form>
    </dialog>
  );
}
