import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useNavigate } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { opishiGreshka } from '../api/greshki';
import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, vzemiVsichkiMarki } from '../api/marki';
import { zadaiStatus } from '../api/produkti';
import type { ProductDetail, StatusOtLentata } from '../api/produkti';
import { vidPaleno, vzemiVsichkiTagove } from '../api/tagove';
import {
  vzemiGaleriyata,
  vzemiSpin360,
  zadaiGaleriyata,
  zadaiSpin360,
} from '../api/produkt-sadarzhanie';
import type {
  ProductImage,
  ProductImageInput,
  SpinImage,
  SpinImageInput,
} from '../api/produkt-sadarzhanie';
import { Ikona } from '../components/Ikona';
import { IzborOtSpisak, PublikuvaneSekciya } from '../components/LentaNaZapisa';
import type { RedVSpisaka } from '../components/LentaNaZapisa';
import { ProzorecZaFaylove } from '../components/ProzorecZaFaylove';
import type { KontekstNaProzoreca, PromyanaNaRed } from '../components/ProzorecZaFaylove';
import { useMestene } from '../hooks/useMestene';
import { obnoviProduktite } from '../hooks/useVrashtane';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';
import { ProduktSekciya } from './ProduktSekciya';

/**
 * Стойностите на трите таксономични секции, от формата (Р230): нищо не се
 * записва при цъкане — всичко тръгва с единия бутон.
 */
export interface TaksonomiiVForma {
  /** Основната категория (И4): трохите, навигацията и подредбата са по нея. */
  categoryId: string;
  categoryIds: string[];

  /** Основната марка: серията виси на нея. */
  brandId: string;
  brandIds: string[];

  tagIds: string[];
}

interface ProduktRedaktiraneLentaProps {
  /** Бутонът „Обновяване“ (при нов: „Публикуване“); без право на запис го няма. */
  update: ReactNode;
  /** Съобщенията под него. */
  notes: ReactNode;
  /** Кутията „Наличност“; при нов продукт я няма. */
  stock: ReactNode;

  /** Продуктът. При нов (`null`) „Публикуване“ и снимките остават `inert` (Р194). */
  produkt: ProductDetail | null;

  /** С колко часовникът на сървъра е пред този на машината, в ms (Р202). */
  clockOffset: number;

  /** Администратор или управител: редакторът само гледа (сървърът му отказва). */
  canWrite: boolean;

  /** Трите секции: стойностите от формата и промяната обратно към нея (Р230). */
  taksonomii: TaksonomiiVForma;
  onTaksonomii: (promyana: Partial<TaksonomiiVForma>) => void;

  /** „Избери поне една…“ от клиентската проверка, по поле. */
  taksonomiiGreshki: { categoryIds?: string; brandIds?: string };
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
  taksonomii,
  onTaksonomii,
  taksonomiiGreshki,
  ...publikuvane
}: ProduktRedaktiraneLentaProps) {
  const sekciya = {
    taksonomii,
    onTaksonomii,
    greshki: taksonomiiGreshki,
    canWrite,
  };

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
      <Galeriya360 produkt={produkt} canWrite={canWrite} />
      <Proizvoditel {...sekciya} />
      <Kategorii {...sekciya} />
      <Etiketi {...sekciya} />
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

const NYAMA_GO = 'Продуктът го няма — някой го е изтрил междувременно.';

interface PublikuvaneProps {
  update: ReactNode;
  notes: ReactNode;
  produkt: ProductDetail | null;
  clockOffset: number;
  canWrite: boolean;
}

/**
 * „Публикуване“ на продукта: общата секция (`LentaNaZapisa`) с продуктовото —
 * пълнотата при публикуване, редът „SEO“ и „Копиране като нова чернова“.
 */
function Publikuvane({ update, notes, produkt, clockOffset, canWrite }: PublikuvaneProps) {
  const kesh = useQueryClient();
  const navigirai = useNavigate();

  const mestene = useMestene({
    // Към списъка (И7): продуктът вече не е тук, а в „Кошче“.
    onSuccess: () => navigirai('/produkti'),
    onError: () => undefined,
  });

  const stranica = produkt && imaStranicaVMagazina(produkt.status);

  return (
    <PublikuvaneSekciya
      zapis={produkt}
      imenaNaStatusite={IME_NA_STATUSA}
      celi={CELI_NA_MENYUTO}
      clockOffset={clockOffset}
      canWrite={canWrite}
      update={update}
      notes={notes}
      smeni={async (status, scheduledFor) => {
        const otgovor = await zadaiStatus(produkt!.id, status as StatusOtLentata, scheduledFor);

        // Секциите в лентата се записват веднага (като табовете по Р212):
        // редът, „Преглед“ и броячите на списъка се опресняват без презареждане.
        kesh.setQueryData(['produkt', otgovor.id], otgovor);
        await obnoviProduktite(kesh, [otgovor.id]);
      }}
      opishiOtkaz={(greshka) =>
        // Липсите за публикуване идват като `errors` по поле с код
        // `product.incomplete` — показват се като списък, както ги показва
        // страницата (Р42).
        greshka instanceof ApiError && greshka.code === 'product.incomplete'
          ? { otkaz: greshka.message, lipsi: Object.values(greshka.errors ?? {}).flat() }
          : { otkaz: opishiGreshka(greshka, NYAMA_GO), lipsi: [] }}
      nyamaGo={NYAMA_GO}
      seo
      kopie={
        canWrite && produkt && (
          <Link className="prod-strana__vrazka" to={`/produkti/nov/kopie/${produkt.id}`}>
            Копиране като нова чернова
          </Link>
        )
      }
      koshche={{
        zaglavie: `Преместване на „${produkt?.name ?? ''}“ в кошчето`,
        tekst: 'Спира да се вижда в магазина. Можеш да го върнеш от „Кошче“, като чернова.',
        premesti: () => mestene.mutateAsync([produkt!.id]),
      }}
      pregled={{
        adres: stranica ? kamProdukt(produkt.slug) : null,
        podskazka: 'Няма страница в магазина: продуктът не е публикуван.',
      }}
    />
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

// --- „Галерия за 360° изглед“ -------------------------------------------------

interface Galeriya360Props {
  produkt: ProductDetail | null;
  canWrite: boolean;
}

/**
 * Кадрите за 360° изглед: работи като „Продуктова галерия“, но по-просто —
 * без роли и без alt текстове, защото кадърът е стъпка от завъртането.
 * Записва веднага през `PUT /api/products/{id}/spin-images`; качванията от
 * поп-ъпа отиват във физическата папка за 360.
 */
function Galeriya360({ produkt, canWrite }: Galeriya360Props) {
  const kesh = useQueryClient();

  const [otvoren, setOtvoren] = useState(false);
  const [otkaz, setOtkaz] = useState<string | null>(null);

  const kadri = useQuery({
    queryKey: ['produkt-spin360', produkt?.id],
    queryFn: () => vzemiSpin360(produkt!.id),
    enabled: produkt !== null,
  });

  const redove = kadri.data ?? [];

  const zapis = useMutation({
    mutationFn: (vhod: SpinImageInput[]) => zadaiSpin360(produkt!.id, vhod),
    networkMode: 'always',
    onSuccess: (rezultat) => {
      setOtkaz(null);
      kesh.setQueryData(['produkt-spin360', produkt!.id], rezultat);
    },
    onError: (greshka: unknown) => {
      setOtkaz(opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'));
      void kadri.refetch();
    },
  });

  function zapishi(vhod: SpinImageInput[]) {
    // Докато списъкът пътува или е паднал, запис няма: PUT праща ЦЕЛИЯ
    // списък и тръгнал от празно, би изтрил наличните кадри тихо.
    if (!kadri.isSuccess) {
      return;
    }

    setOtkaz(null);
    zapis.mutate(vhod);
  }

  /**
   * „Добави избраните (N)“: прозорецът ги подава вече сортирани по име на
   * файла. Добавените отиват в края на списъка; вече добавен кадър се
   * пропуска — както прави галерията.
   */
  function dobaviKadri(idta: string[]) {
    setOtvoren(false);

    const veche = new Set(redove.map((red) => red.mediaAssetId));
    const novi = idta.filter((id) => !veche.has(id));

    if (novi.length === 0) {
      return;
    }

    zapishi([
      ...redove.map((red) => ({ id: red.id, mediaAssetId: red.mediaAssetId })),
      ...novi.map((mediaAssetId) => ({ id: null, mediaAssetId })),
    ]);
  }

  function mahniKadar(red: SpinImage) {
    zapishi(redove
      .filter((drug) => drug !== red)
      .map((drug) => ({ id: drug.id, mediaAssetId: drug.mediaAssetId })));
  }

  return (
    <>
      <ProduktSekciya title="Галерия за 360° изглед (по избор)" active={produkt !== null}>
        <div className="prod-strana__telo">
          {redove.length > 0 && (
            <ul className="prod-strana__galeriya">
              {redove.map((red, nomer) => (
                <li key={red.id} className="prod-strana__galeriya-red">
                  <span className="prod-strana__miniatyura">
                    <img src={red.thumbUrl ?? red.url} alt="" loading="lazy" />
                  </span>

                  {/* Номерът на позицията: редът тук е редът на въртене. */}
                  <span className="prod-strana__nomer" aria-hidden="true">
                    {nomer + 1}
                  </span>

                  {canWrite && (
                    <button
                      type="button"
                      className="prod-strana__mahni"
                      aria-label={`Махни кадър ${nomer + 1}: ${red.fileName}`}
                      onClick={() => mahniKadar(red)}
                    >
                      ×
                    </button>
                  )}
                </li>
              ))}
            </ul>
          )}

          <button
            type="button"
            className="prod-strana__vrazka"
            onClick={() => setOtvoren(true)}
          >
            Добави продукти за 360 градусов изглед
          </button>

          {produkt !== null && kadri.isLoadingError && (
            <p className="forma__greshka" role="alert">
              Кадрите не се заредиха. Опресни страницата, преди да добавяш.
            </p>
          )}

          {otkaz && (
            <p className="forma__greshka" role="alert">
              {otkaz}
            </p>
          )}
        </div>
      </ProduktSekciya>

      <ProzorecZaFaylove
        otvoren={otvoren}
        kontekst="spin360"
        onZatvori={() => setOtvoren(false)}
        onDobavi={dobaviKadri}
      />
    </>
  );
}

// --- Трите таксономични секции (Р229, Р230) -----------------------------------

interface TaksonomiiGreshki {
  categoryIds?: string;
  brandIds?: string;
}

interface SekciyaProps {
  taksonomii: TaksonomiiVForma;
  onTaksonomii: (promyana: Partial<TaksonomiiVForma>) => void;
  greshki: TaksonomiiGreshki;
  canWrite: boolean;
}

/**
 * Изборът при цъкане (И4): отметка = в набора. Първата отметка става основна
 * сама; свалянето на основната я дава на първия останал отметнат по реда на
 * списъка. Термин извън списъка на екрана никога не отпада тихо: пипа се само
 * цъкнатото ид.
 */
function cakni(
  id: string,
  izbrani: string[],
  osnovna: string,
  redove: RedVSpisaka[],
): { izbrani: string[]; osnovna: string } {
  if (!izbrani.includes(id)) {
    return { izbrani: [...izbrani, id], osnovna: osnovna === '' ? id : osnovna };
  }

  const ostanali = izbrani.filter((drugo) => drugo !== id);

  if (osnovna !== id) {
    return { izbrani: ostanali, osnovna };
  }

  // Основната пада: поема я първият останал отметнат по реда на списъка, а
  // отметнат извън списъка — по реда на набора. Свалянето на последната
  // отметка е позволено на екрана — записът го спира с грешката.
  const vSpisaka = redove.find((red) => ostanali.includes(red.id))?.id;

  return { izbrani: ostanali, osnovna: vSpisaka ?? ostanali[0] ?? '' };
}

/**
 * Това е марката (`brandId`), не `manufacturerName` от данните за безопасност.
 * Името идва от образеца и при свързването двете лесно се бъркат.
 */
function Proizvoditel({ taksonomii, onTaksonomii, greshki, canWrite }: SekciyaProps) {
  const marki = useQuery({
    queryKey: ['marki', 'spisak-za-lentata'],
    queryFn: vzemiVsichkiMarki,
    staleTime: 5 * 60 * 1000,
  });

  const redove = marki.data?.map((marka) => ({
    id: marka.id,
    ime: marka.name,
    otstap: 0,
    skrit: !marka.isActive,
  }));

  return (
    <ProduktSekciya title="Продукти производител" active>
      <IzborOtSpisak
        zaglavie="Всички марки"
        redove={redove}
        neuspeh={marki.isLoadingError}
        neZaredeni={MARKITE_NE_SE_ZAREDIHA}
        prazno="Няма марки."
        izbrani={taksonomii.brandIds}
        osnovna={taksonomii.brandId}
        greshka={greshki.brandIds}
        pole="brandIds"
        canWrite={canWrite}
        onCakni={(id, spisak) => {
          const sled = cakni(id, taksonomii.brandIds, taksonomii.brandId, spisak);

          onTaksonomii({ brandIds: sled.izbrani, brandId: sled.osnovna });
        }}
        onOsnovna={(id) => onTaksonomii({ brandId: id })}
      />
    </ProduktSekciya>
  );
}

function Kategorii({ taksonomii, onTaksonomii, greshki, canWrite }: SekciyaProps) {
  const darvo = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    staleTime: 5 * 60 * 1000,
  });

  // Редът на дървото, с отстъп по дълбочината (И2); пази се и при запис.
  const redove = darvo.data && splesni(darvo.data).map(({ vazel }) => ({
    id: vazel.id,
    ime: vazel.name,
    otstap: vazel.depth,
    skrit: !vazel.isActive,
  }));

  return (
    <ProduktSekciya title="Категории продукти" active>
      <IzborOtSpisak
        zaglavie="Всички категории"
        redove={redove}
        neuspeh={darvo.isLoadingError}
        neZaredeni="Категориите не се заредиха. Опресни страницата."
        prazno="Няма категории."
        izbrani={taksonomii.categoryIds}
        osnovna={taksonomii.categoryId}
        greshka={greshki.categoryIds}
        pole="categoryIds"
        canWrite={canWrite}
        onCakni={(id, spisak) => {
          const sled = cakni(id, taksonomii.categoryIds, taksonomii.categoryId, spisak);

          onTaksonomii({ categoryIds: sled.izbrani, categoryId: sled.osnovna });
        }}
        onOsnovna={(id) => onTaksonomii({ categoryId: id })}
      />
    </ProduktSekciya>
  );
}

/** Етикетите: само избор от съществуващите (И7), без кръгче — основна няма. */
function Etiketi({ taksonomii, onTaksonomii, canWrite }: SekciyaProps) {
  const tagove = useQuery({
    queryKey: ['tagove', 'spisak-za-lentata'],
    queryFn: vzemiVsichkiTagove,
    staleTime: 5 * 60 * 1000,
  });

  // Два тага с равни имена се различават по вида в скоби: „За него (повод)“.
  const broyki = new Map<string, number>();

  for (const tag of tagove.data ?? []) {
    broyki.set(tag.name, (broyki.get(tag.name) ?? 0) + 1);
  }

  const redove = tagove.data?.map((tag) => ({
    id: tag.id,
    ime: (broyki.get(tag.name) ?? 0) > 1 ? `${tag.name} (${vidPaleno(tag.kind)})` : tag.name,
    otstap: 0,
    skrit: !tag.isActive,
  }));

  return (
    <ProduktSekciya title="Етикети на продукта" active>
      <IzborOtSpisak
        redove={redove}
        neuspeh={tagove.isLoadingError}
        neZaredeni="Таговете не се заредиха. Опресни страницата."
        prazno="Няма тагове."
        izbrani={taksonomii.tagIds}
        canWrite={canWrite}
        onCakni={(id) => {
          onTaksonomii({
            tagIds: taksonomii.tagIds.includes(id)
              ? taksonomii.tagIds.filter((drugo) => drugo !== id)
              : [...taksonomii.tagIds, id],
          });
        }}
      />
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
