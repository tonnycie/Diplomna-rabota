import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useNavigate } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { opishiGreshka } from '../api/greshki';
import { zadaiStatus } from '../api/produkti';
import type { ProductDetail, StatusOtLentata } from '../api/produkti';
import { vzemiGaleriyata, zadaiGaleriyata } from '../api/produkt-sadarzhanie';
import type { ProductImage, ProductImageInput } from '../api/produkt-sadarzhanie';
import { Ikona } from '../components/Ikona';
import { ProzorecZaFaylove } from '../components/ProzorecZaFaylove';
import type { KontekstNaProzoreca, PromyanaNaRed } from '../components/ProzorecZaFaylove';
import { Vapros } from '../components/Vapros';
import { NEPALNA_DATA } from '../components/VhodSData';
import { useMestene } from '../hooks/useMestene';
import { obnoviProduktite } from '../hooks/useVrashtane';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';
import { ProduktSekciya } from './ProduktSekciya';

interface ProduktRedaktiraneLentaProps {
  /** Бутонът „Обновяване“; без право на запис го няма. */
  update: ReactNode;
  /** Съобщенията под него. */
  notes: ReactNode;
  /** Кутията „Наличност“; при нов продукт я няма. */
  stock: ReactNode;

  /** Продуктът. При нов (`null`) трите работещи секции остават `inert` (Р194). */
  produkt: ProductDetail | null;

  /** С колко часовникът на сървъра е пред този на машината, в ms (Р202). */
  clockOffset: number;

  /** Администратор или управител: редакторът само гледа (сървърът му отказва). */
  canWrite: boolean;
}

/**
 * Осемте секции вдясно, в реда от образеца на собственика (Р194), и „Наличност“ след
 * първата (И5). Работят „Публикуване“ (Р224, Р225), „Изображение за продукт“ и
 * „Продуктова галерия“ (Р228), „Обновяване“ (Р199) и „Наличност“.
 */
export function ProduktRedaktiraneLenta({
  stock,
  produkt,
  clockOffset,
  canWrite,
  ...publikuvane
}: ProduktRedaktiraneLentaProps) {
  return (
    <aside className="prod-strana__dyasno">
      <Publikuvane
        {...publikuvane}
        produkt={produkt}
        clockOffset={clockOffset}
        canWrite={canWrite}
      />
      {stock}
      <SnimkiVLentata produkt={produkt} canWrite={canWrite} />
      <Galeriya360 />
      <Proizvoditel />
      <Kategorii />
      <Etiketi />
      <Otzivi />
    </aside>
  );
}

// --- „Публикуване“ (Р224, Р225) ---------------------------------------------

/** Етикетите на реда „Статус“: панелът говори като WooCommerce (И1). */
const IME_NA_STATUSA: Record<string, string> = {
  Draft: 'Чернова',
  PendingReview: 'Очакваща преглед',
  Published: 'Публична',
  Scheduled: 'Насрочен',
  Hidden: 'Скрит',
  Discontinued: 'Изчерпан',
  Trashed: 'В кошчето',
};

/** Трите цели на менюто (И1); текущото „друго“ състояние се добавя отпред (И3). */
const CELI_NA_MENYUTO: { kod: StatusOtLentata; etiket: string }[] = [
  { kod: 'Published', etiket: 'Публична' },
  { kod: 'PendingReview', etiket: 'Очакваща преглед' },
  { kod: 'Draft', etiket: 'Чернова' },
];

const IKONA_STATUS = 'M12 14.5V21M8 3.5h8l-1 5.5 3 3.5v2H6v-2L9 9z';
const IKONA_DATA =
  'M7 3v3M17 3v3M4 9.5h16M5.5 5h13A1.5 1.5 0 0 1 20 6.5v12a1.5 1.5 0 0 1-1.5 1.5h-13'
  + 'A1.5 1.5 0 0 1 4 18.5v-12A1.5 1.5 0 0 1 5.5 5z';

const MINALA_DATA = 'Не може да се избере такава дата.';

/** Месеците за менюто, като на образеца: „10-окт.“. */
const MESETSI = [
  'яну', 'фев', 'мар', 'апр', 'май', 'юни', 'юли', 'авг', 'сеп', 'окт', 'ное', 'дек',
].map((ime, nomer) => ({ nomer: nomer + 1, etiket: `${nomer + 1}-${ime}.` }));

function denIChas(moment: string): string {
  const data = new Date(moment);
  const dve = (chislo: number) => String(chislo).padStart(2, '0');

  return `${dve(data.getDate())}.${dve(data.getMonth() + 1)}.${data.getFullYear()}`
    + ` в ${dve(data.getHours())}:${dve(data.getMinutes())}`;
}

/** Петте полета на датата, попълнени от момент. */
interface PoletaNaData {
  den: string;
  mesec: number;
  godina: string;
  chas: string;
  minuti: string;
}

function kamPoleta(moment: Date): PoletaNaData {
  return {
    den: String(moment.getDate()),
    mesec: moment.getMonth() + 1,
    godina: String(moment.getFullYear()),
    chas: String(moment.getHours()).padStart(2, '0'),
    minuti: String(moment.getMinutes()).padStart(2, '0'),
  };
}

/** Цяло число от полето, или NaN при празно и нечетимо. */
function kamChislo(pole: string): number {
  const tekst = pole.trim();

  return /^\d+$/.test(tekst) ? Number(tekst) : NaN;
}

/** Сглобеният момент, или null при непълна или несглобима дата. */
function otPoleta({ den, mesec, godina, chas, minuti }: PoletaNaData): Date | null {
  const d = kamChislo(den);
  const g = kamChislo(godina);
  const ch = kamChislo(chas);
  const m = kamChislo(minuti);

  if ([d, g, ch, m].some(Number.isNaN)) {
    return null;
  }

  const data = new Date(g, mesec - 1, d, ch, m);

  // „31 февруари“ се прелива в март: сглобеното трябва да върне същите числа.
  return data.getFullYear() === g
    && data.getMonth() === mesec - 1
    && data.getDate() === d
    && data.getHours() === ch
    && data.getMinutes() === m
    ? data
    : null;
}

interface PublikuvaneProps {
  update: ReactNode;
  notes: ReactNode;
  produkt: ProductDetail | null;
  clockOffset: number;
  canWrite: boolean;
}

function Publikuvane({ update, notes, produkt, clockOffset, canWrite }: PublikuvaneProps) {
  const kesh = useQueryClient();
  const navigirai = useNavigate();

  const [otvoreno, setOtvoreno] = useState<'status' | 'data' | null>(null);
  const [izbranStatus, setIzbranStatus] = useState<string>('Draft');
  const [poleta, setPoleta] = useState<PoletaNaData>(() => kamPoleta(new Date()));
  const [otkaz, setOtkaz] = useState<string | null>(null);
  const [lipsi, setLipsi] = useState<string[]>([]);
  const [pitaZaKoshche, setPitaZaKoshche] = useState(false);

  /** Часът на сървъра сега (Р202): миналото се мери по него, не по машината. */
  const sarvarnoSega = () => new Date(Date.now() + clockOffset);

  const smyana = useMutation({
    mutationFn: ({ status, scheduledFor }: { status: StatusOtLentata; scheduledFor?: string }) =>
      zadaiStatus(produkt!.id, status, scheduledFor),
    networkMode: 'always',
    onSuccess: async (otgovor) => {
      setOtvoreno(null);
      setOtkaz(null);
      setLipsi([]);

      // Секциите в лентата се записват веднага (като табовете по Р212):
      // редът, „Преглед“ и броячите на списъка се опресняват без презареждане.
      kesh.setQueryData(['produkt', otgovor.id], otgovor);
      await obnoviProduktite(kesh, [otgovor.id]);
    },
    onError: (greshka: unknown) => {
      // Липсите за публикуване идват като `errors` по поле с код
      // `product.incomplete` — показват се като списък, както ги показва
      // страницата (Р42).
      if (greshka instanceof ApiError && greshka.code === 'product.incomplete') {
        setOtkaz(greshka.message);
        setLipsi(Object.values(greshka.errors ?? {}).flat());

        return;
      }

      setOtkaz(opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'));
      setLipsi([]);
    },
  });

  const mestene = useMestene({
    onSuccess: () => {
      setPitaZaKoshche(false);

      // Към списъка (И7): продуктът вече не е тук, а в „Кошче“.
      navigirai('/produkti');
    },
    onError: (greshka) => {
      setPitaZaKoshche(false);
      setOtkaz(opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'));
      setLipsi([]);
    },
  });

  const status = produkt?.status ?? 'Draft';

  // Менюто предлага трите цели + текущото състояние, когато е друго (И3):
  // иначе редът би лъгал, че продуктът е в едно от трите.
  const optsii = CELI_NA_MENYUTO.some((cel) => cel.kod === status)
    ? CELI_NA_MENYUTO
    : [{ kod: status as StatusOtLentata, etiket: IME_NA_STATUSA[status] ?? status }, ...CELI_NA_MENYUTO];

  function otvoriStatusa() {
    setIzbranStatus(status);
    setOtkaz(null);
    setLipsi([]);
    setOtvoreno('status');
  }

  function zapishiStatusa() {
    // Повторният идентичен избор не праща нищо: няма какво да се промени.
    if (izbranStatus === status) {
      setOtvoreno(null);

      return;
    }

    smyana.mutate({ status: izbranStatus as StatusOtLentata });
  }

  function otvoriData() {
    setPoleta(kamPoleta(
      produkt?.scheduledFor ? new Date(produkt.scheduledFor) : sarvarnoSega()));
    setOtkaz(null);
    setLipsi([]);
    setOtvoreno('data');
  }

  function zapishiData() {
    const moment = otPoleta(poleta);

    if (!moment) {
      setOtkaz(NEPALNA_DATA);
      setLipsi([]);

      return;
    }

    // Минала или сегашна дата: съобщението от заданието и полетата се
    // връщат на сегашната, по часовника на СЪРВЪРА (И4). Той проверява
    // винаги — това тук е само удобството да не пътува обречена заявка.
    if (moment.getTime() <= sarvarnoSega().getTime()) {
      setOtkaz(MINALA_DATA);
      setLipsi([]);
      setPoleta(kamPoleta(sarvarnoSega()));

      return;
    }

    smyana.mutate({ status: 'Scheduled', scheduledFor: moment.toISOString() });
  }

  const redNaData = produkt?.status === 'Scheduled' && produkt.scheduledFor
    ? { nadpis: 'Насрочено за', moment: produkt.scheduledFor, redaktirane: true }
    : produkt?.status === 'Published' && produkt.publishedAt
      // Датата на първото публикуване носи смисъл за търсачките и не се
      // пренаписва: редът е само за четене.
      ? { nadpis: 'Публикувано на', moment: produkt.publishedAt, redaktirane: false }
      : produkt?.publishedAt
        ? { nadpis: 'Публикувано на', moment: produkt.publishedAt, redaktirane: true }
        : { nadpis: 'Публикувано на', moment: null, redaktirane: true };

  const stranica = produkt && imaStranicaVMagazina(produkt.status);

  return (
    <ProduktSekciya title="Публикуване" active>
      <div className="prod-strana__telo" inert={!produkt}>
        <div className="prod-strana__s-ikona">
          <Ikona path={IKONA_STATUS} />
          <div className="prod-strana__red-sas-stoynost">
            <p className="prod-strana__red-nadpis">
              Статус: <strong>{IME_NA_STATUSA[status] ?? status}</strong>{' '}
              {canWrite && otvoreno !== 'status' && (
                <button
                  type="button"
                  className="prod-strana__vrazka"
                  onClick={otvoriStatusa}
                >
                  Редактиране
                </button>
              )}
            </p>

            {otvoreno === 'status' && (
              <div className="prod-strana__redakciya">
                <select
                  className="forma__vhod prod-strana__status-izbor"
                  aria-label="Нов статус"
                  value={izbranStatus}
                  onChange={(event) => setIzbranStatus(event.target.value)}
                >
                  {optsii.map(({ kod, etiket }) => (
                    <option key={kod} value={kod}>
                      {etiket}
                    </option>
                  ))}
                </select>

                <div className="prod-strana__redakciya-butoni">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={smyana.isPending}
                    onClick={zapishiStatusa}
                  >
                    Добре
                  </button>
                  <button
                    type="button"
                    className="prod-strana__vrazka"
                    onClick={() => {
                      setOtvoreno(null);
                      setOtkaz(null);
                      setLipsi([]);
                    }}
                  >
                    Отказ
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>

        <div className="prod-strana__s-ikona">
          <Ikona path={IKONA_DATA} />
          <div className="prod-strana__red-sas-stoynost">
            <p className="prod-strana__red-nadpis">
              {redNaData.nadpis}:{' '}
              <strong>{redNaData.moment ? denIChas(redNaData.moment) : '—'}</strong>{' '}
              {canWrite && redNaData.redaktirane && otvoreno !== 'data' && (
                <button type="button" className="prod-strana__vrazka" onClick={otvoriData}>
                  Редактиране
                </button>
              )}
            </p>

            {otvoreno === 'data' && (
              <div className="prod-strana__redakciya">
                <div className="prod-strana__data-poleta">
                  <label>
                    <span className="sr">Ден</span>
                    <input
                      className="forma__vhod prod-strana__pole-den"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.den}
                      onChange={(event) => setPoleta({ ...poleta, den: event.target.value })}
                    />
                  </label>
                  <label>
                    <span className="sr">Месец</span>
                    <select
                      className="forma__vhod prod-strana__pole-mesec"
                      value={poleta.mesec}
                      onChange={(event) =>
                        setPoleta({ ...poleta, mesec: Number(event.target.value) })}
                    >
                      {MESETSI.map(({ nomer, etiket }) => (
                        <option key={nomer} value={nomer}>
                          {etiket}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    <span className="sr">Година</span>
                    <input
                      className="forma__vhod prod-strana__pole-godina"
                      inputMode="numeric"
                      maxLength={4}
                      value={poleta.godina}
                      onChange={(event) => setPoleta({ ...poleta, godina: event.target.value })}
                    />
                  </label>
                  <span aria-hidden="true">в</span>
                  <label>
                    <span className="sr">Час</span>
                    <input
                      className="forma__vhod prod-strana__pole-chas"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.chas}
                      onChange={(event) => setPoleta({ ...poleta, chas: event.target.value })}
                    />
                  </label>
                  <span aria-hidden="true">:</span>
                  <label>
                    <span className="sr">Минути</span>
                    <input
                      className="forma__vhod prod-strana__pole-chas"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.minuti}
                      onChange={(event) => setPoleta({ ...poleta, minuti: event.target.value })}
                    />
                  </label>
                </div>

                <div className="prod-strana__redakciya-butoni">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={smyana.isPending}
                    onClick={zapishiData}
                  >
                    Добре
                  </button>
                  <button
                    type="button"
                    className="prod-strana__vrazka"
                    onClick={() => {
                      setOtvoreno(null);
                      setOtkaz(null);
                      setLipsi([]);
                    }}
                  >
                    Отказ
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>

        {otkaz && (
          <div role="alert">
            <p className="forma__greshka">{otkaz}</p>

            {lipsi.length > 0 && (
              <ul className="prod-strana__lipsi">
                {lipsi.map((lipsa) => (
                  <li key={lipsa}>{lipsa}</li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

      <p className="prod-strana__seo" inert>
        <Ikona path="M4 20v-7M9.5 20V9M15 20v-6M20.5 20V5" />
        SEO: — / 100
      </p>

      <div className="prod-strana__deystviya" inert={!produkt}>
        {canWrite && produkt && (
          <Link className="prod-strana__vrazka" to={`/produkti/nov/kopie/${produkt.id}`}>
            Копиране като нова чернова
          </Link>
        )}

        {canWrite && (
          <button
            type="button"
            className="prod-strana__vrazka prod-strana__vrazka--opasno"
            onClick={() => setPitaZaKoshche(true)}
          >
            Преместване в кошчето
          </button>
        )}

        <div className="prod-strana__butoni">
          {stranica ? (
            <a
              className="forma__but"
              href={kamProdukt(produkt.slug)}
              target="_blank"
              rel="noreferrer"
            >
              Преглед
            </a>
          ) : (
            <button
              type="button"
              className="forma__but"
              aria-disabled="true"
              title="Няма страница в магазина: продуктът не е публикуван."
            >
              Преглед
            </button>
          )}
          {update}
        </div>

        {notes}
      </div>

      {pitaZaKoshche && produkt && (
        <Vapros
          title={`Преместване на „${produkt.name}“ в кошчето`}
          text="Спира да се вижда в магазина. Можеш да го върнеш от „Кошче“, като чернова."
          confirmLabel="Премести"
          busy={mestene.isPending}
          onConfirm={() => mestene.mutate([produkt.id])}
          onClose={() => setPitaZaKoshche(false)}
        />
      )}
    </ProduktSekciya>
  );
}

// --- „Изображение за продукт“ и „Продуктова галерия“ (Р228) -------------------

const OCHERTANIE_SNIMKA = 'M4 5.5h16v13H4zM4 16l4.5-4.5 4 4L15 13l5 4.5M15.5 9.2h.01';

function kamVhod(redove: ProductImage[]): ProductImageInput[] {
  return redove.map((red) => ({
    id: red.id || null,
    mediaAssetId: red.mediaAssetId,
    role: red.role,
    altText: red.altText,
  }));
}

interface SnimkiVLentataProps {
  produkt: ProductDetail | null;
  canWrite: boolean;
}

/**
 * Двете секции са един изглед върху галерията на продукта: „Изображение за
 * продукт“ е редът с роля „Главна“, „Продуктова галерия“ — останалите (Р228).
 * Пишат веднага през готовия `PUT /api/products/{id}/images`.
 */
function SnimkiVLentata({ produkt, canWrite }: SnimkiVLentataProps) {
  const kesh = useQueryClient();

  const [prozorec, setProzorec] = useState<KontekstNaProzoreca | null>(null);
  const [otkaz, setOtkaz] = useState<{ kade: 'glavna' | 'galeriya'; tekst: string } | null>(null);

  const galeriya = useQuery({
    queryKey: ['produkt-galeriya', produkt?.id],
    queryFn: () => vzemiGaleriyata(produkt!.id),
    enabled: produkt !== null,
  });

  const redove = galeriya.data ?? [];
  const glavna = redove.find((red) => red.role === 'Main') ?? null;
  const ostanali = redove.filter((red) => red.role !== 'Main');

  const zapis = useMutation({
    mutationFn: ({ vhod }: { vhod: ProductImageInput[]; kade: 'glavna' | 'galeriya' }) =>
      zadaiGaleriyata(produkt!.id, vhod),
    networkMode: 'always',
    onSuccess: async (rezultat) => {
      setOtkaz(null);
      kesh.setQueryData(['produkt-galeriya', produkt!.id], rezultat);

      // Продуктът носи липсите за публикуване и главната снимка; списъкът —
      // колоната със снимката.
      await kesh.invalidateQueries({ queryKey: ['produkt', produkt!.id] });
      await kesh.invalidateQueries({ queryKey: ['produkti'] });
    },
    onError: (greshka: unknown, { kade }) => {
      // Отказът на сървъра — снимка, показвана от вариант, не се маха — се
      // чете под секцията, от която е тръгнало действието.
      setOtkaz({
        kade,
        tekst: opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'),
      });
      void galeriya.refetch();
    },
  });

  function zapishi(vhod: ProductImageInput[], kade: 'glavna' | 'galeriya') {
    setOtkaz(null);
    zapis.mutate({ vhod, kade });
  }

  /**
   * „Задаване на изображение за продукта“: на снимка от галерията само ѝ дава
   * ролята (старата главна я губи); нова влиза като нов ред с ролята (Р228).
   */
  function zadayGlavna(mediaAssetId: string) {
    setProzorec(null);

    const vhod = kamVhod(redove).map((red) => ({
      ...red,
      role: red.mediaAssetId === mediaAssetId
        ? 'Main'
        : red.role === 'Main'
          ? null
          : red.role,
    }));

    if (!redove.some((red) => red.mediaAssetId === mediaAssetId)) {
      vhod.push({ id: null, mediaAssetId, role: 'Main', altText: null });
    }

    zapishi(vhod, 'glavna');
  }

  /** „Премахване на изображението на продукта“ маха реда, не само ролята. */
  function mahniGlavnata() {
    if (glavna) {
      zapishi(kamVhod(redove.filter((red) => red !== glavna)), 'glavna');
    }
  }

  /** Добавените влизат в края; първата снимка в празна галерия става главна (И8, Р228). */
  function dobaviVGaleriyata(idta: string[]) {
    setProzorec(null);

    const veche = new Set(redove.map((red) => red.mediaAssetId));
    const novi = idta.filter((id) => !veche.has(id));

    if (novi.length === 0) {
      return;
    }

    // Без главна първата добавена я поема: тя отива в решетката на каталога,
    // а галерия без главна не се публикува — както в стария таб.
    const imaGlavna = redove.some((red) => red.role === 'Main');

    zapishi(
      [
        ...kamVhod(redove),
        ...novi.map((mediaAssetId, nomer) => ({
          id: null,
          mediaAssetId,
          role: !imaGlavna && nomer === 0 ? 'Main' : null,
          altText: null,
        })),
      ],
      'galeriya',
    );
  }

  function mahniOtGaleriyata(red: ProductImage) {
    zapishi(kamVhod(redove.filter((drug) => drug !== red)), 'galeriya');
  }

  /** Ролята и алт текстът за продукта, от „Подробности за файла“ (Р228). */
  function promeniRed(mediaAssetId: string, promyana: PromyanaNaRed) {
    const vhod = kamVhod(redove).map((red) => {
      if (red.mediaAssetId !== mediaAssetId) {
        // Нова главна е една: даваш ли ролята, старата я губи.
        return promyana.role === 'Main' && red.role === 'Main'
          ? { ...red, role: null }
          : red;
      }

      return {
        ...red,
        ...(promyana.role !== undefined ? { role: promyana.role } : {}),
        ...(promyana.altText !== undefined ? { altText: promyana.altText } : {}),
      };
    });

    zapishi(vhod, prozorec === 'glavna' ? 'glavna' : 'galeriya');
  }

  return (
    <>
      <ProduktSekciya title="Изображение за продукт" active={produkt !== null}>
        <div className="prod-strana__telo">
          <button
            type="button"
            className="prod-strana__snimka-but"
            aria-label={
              glavna ? 'Смяна на изображението за продукта' : 'Избор на изображение за продукта'
            }
            onClick={() => setProzorec('glavna')}
          >
            <span className="prod-strana__snimka">
              {glavna ? (
                <img src={glavna.thumbUrl ?? glavna.url} alt={glavna.altText ?? ''} />
              ) : (
                <Ikona path={OCHERTANIE_SNIMKA} size={40} />
              )}
            </span>
          </button>

          <p className="prod-strana__podskazka">
            За да редактираш или промениш изображението, натисни върху него.
          </p>

          {canWrite && glavna && (
            <button
              type="button"
              className="prod-strana__vrazka prod-strana__vrazka--opasno"
              onClick={mahniGlavnata}
            >
              Премахване на изображението на продукта
            </button>
          )}

          {otkaz?.kade === 'glavna' && (
            <p className="forma__greshka" role="alert">
              {otkaz.tekst}
            </p>
          )}
        </div>
      </ProduktSekciya>

      <ProduktSekciya title="Продуктова галерия" active={produkt !== null}>
        <div className="prod-strana__telo">
          <ul className="prod-strana__galeriya">
            {ostanali.length === 0 && (
              <li>
                <span className="prod-strana__miniatyura">
                  <Ikona path={OCHERTANIE_SNIMKA} size={24} />
                </span>
              </li>
            )}

            {ostanali.map((red) => (
              <li key={red.id || red.mediaAssetId} className="prod-strana__galeriya-red">
                <span className="prod-strana__miniatyura">
                  <img src={red.thumbUrl ?? red.url} alt={red.altText ?? ''} loading="lazy" />
                </span>

                {canWrite && (
                  <button
                    type="button"
                    className="prod-strana__mahni"
                    aria-label={`Махни от галерията: ${red.fileName ?? red.altText ?? ''}`}
                    onClick={() => mahniOtGaleriyata(red)}
                  >
                    ×
                  </button>
                )}
              </li>
            ))}
          </ul>

          <button
            type="button"
            className="prod-strana__vrazka"
            onClick={() => setProzorec('galeriya')}
          >
            Добавяне на изображения към галерията на продукта
          </button>

          {otkaz?.kade === 'galeriya' && (
            <p className="forma__greshka" role="alert">
              {otkaz.tekst}
            </p>
          )}
        </div>
      </ProduktSekciya>

      <ProzorecZaFaylove
        otvoren={prozorec !== null}
        kontekst={prozorec ?? 'glavna'}
        nachalno={prozorec === 'glavna' ? (glavna?.mediaAssetId ?? null) : null}
        onZatvori={() => setProzorec(null)}
        onGlavna={zadayGlavna}
        onDobavi={dobaviVGaleriyata}
        redVGaleriyata={(mediaAssetId) =>
          redove.find((red) => red.mediaAssetId === mediaAssetId)}
        onPromyanaNaReda={promeniRed}
      />
    </>
  );
}

// --- Неработещите секции (Р194): само вид, своя задача ги чака ----------------

function Galeriya360() {
  return (
    <ProduktSekciya title="Галерия за 360° изглед (по избор)">
      <div className="prod-strana__telo">
        <button type="button" className="prod-strana__vrazka">
          Добавяне на снимки за 360° изглед
        </button>
      </div>
    </ProduktSekciya>
  );
}

interface Otmetka {
  name: string;
  /** Нивото в дървото; най-горното е 0. */
  level: number;
}

// Примерни. Отпадат, когато секцията се свърже: истинските марки не се четат.
const PRIMERNI_MARKI: Otmetka[] = [1, 2, 3, 4, 5, 6].map((nomer) => ({
  name: `Марка ${nomer}`,
  level: 0,
}));

/**
 * Това е марката (`brandId`), не `manufacturerName` от данните за безопасност.
 * Името идва от образеца и при свързването двете лесно се бъркат.
 */
function Proizvoditel() {
  return (
    <ProduktSekciya title="Продукти производител">
      <IzborOtSpisak
        allLabel="Всички производители"
        items={PRIMERNI_MARKI}
        addLabel="+ Добави нова търговска марка"
      />
    </ProduktSekciya>
  );
}

// Примерни. Отпадат, когато секцията се свърже: истинското дърво не се чете.
const PRIMERNI_KATEGORII: Otmetka[] = [
  { name: 'Категория 1', level: 0 },
  { name: 'Подкатегория 1.1', level: 1 },
  { name: 'Подкатегория 1.1.1', level: 2 },
  { name: 'Подкатегория 1.1.2', level: 2 },
  { name: 'Подкатегория 1.2', level: 1 },
  { name: 'Категория 2', level: 0 },
];

function Kategorii() {
  return (
    <ProduktSekciya title="Категории продукти">
      <IzborOtSpisak
        allLabel="Всички категории"
        items={PRIMERNI_KATEGORII}
        addLabel="+ Добавяне на нова категория"
      />
    </ProduktSekciya>
  );
}

/** Отстъпът на едно ниво, в пиксели. */
const OTSTAP_NA_NIVO = 18;

interface IzborOtSpisakProps {
  allLabel: string;
  items: Otmetka[];
  addLabel: string;
}

/** Общото за марките и категориите: два таба, отметки и добавяне. */
function IzborOtSpisak({ allLabel, items, addLabel }: IzborOtSpisakProps) {
  return (
    <div className="prod-strana__telo">
      <div className="prod-strana__tabove">
        <button type="button" className="prod-strana__tab prod-strana__tab--akt">
          {allLabel}
        </button>
        <button type="button" className="prod-strana__tab">
          Най-използвани
        </button>
      </div>

      <ul className="prod-strana__spisak">
        {items.map(({ name, level }) => (
          <li key={name} style={{ paddingLeft: level * OTSTAP_NA_NIVO }}>
            <label className="prod-strana__otmetka">
              <input type="checkbox" />
              {name}
            </label>
          </li>
        ))}
      </ul>

      <button type="button" className="prod-strana__vrazka">
        {addLabel}
      </button>
    </div>
  );
}

// Примерен. Отпада, когато секцията се свърже.
const PRIMERNI_ETIKETI = ['Етикет 1'];

function Etiketi() {
  return (
    <ProduktSekciya title="Етикети на продукта">
      <div className="prod-strana__telo">
        <div className="prod-strana__etiketi">
          <input className="forma__vhod" type="text" aria-label="Нов етикет" />
          <button type="button" className="forma__but">
            Нов
          </button>
        </div>
        <p className="prod-strana__podskazka">Разделяй етикетите със запетаи</p>

        {PRIMERNI_ETIKETI.map((etiket) => (
          <p key={etiket} className="prod-strana__etiket">
            <button type="button" aria-label={`Махане на „${etiket}“`}>
              ×
            </button>
            {etiket}
          </p>
        ))}

        <button type="button" className="prod-strana__vrazka">
          Избери от най-използваните етикети
        </button>
      </div>
    </ProduktSekciya>
  );
}

function Otzivi() {
  return (
    <ProduktSekciya title="Отзиви">
      <div className="prod-strana__telo">
        <button type="button" className="prod-strana__hapche">
          Добавяне на коментар
        </button>
        <p className="prod-strana__podskazka">Няма коментари.</p>
      </div>
    </ProduktSekciya>
  );
}
