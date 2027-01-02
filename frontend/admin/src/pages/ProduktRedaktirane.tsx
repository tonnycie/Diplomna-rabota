import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import { flushSync } from 'react-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { otmestvane } from '@shared/ostavashto';

import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { redaktirayProdukt, sazdayProdukt, vzemiProdukt, zadaiStatus } from '../api/produkti';
import type { ProductDetail, ProductUpdate } from '../api/produkti';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { cenaZaZapis, kamPole, otPole } from '../cenaVPole';
import type { CeniVPoleta } from '../cenaVPole';
import { PazachNaPromenite } from '../components/PazachNaPromenite';
import { NEPALNA_DATA } from '../components/VhodSData';
import { VizualenRedaktor } from '../components/VizualenRedaktor';
import { dostavkaOtZapisa, dostavkaZaZapis, greshkiVDostavkata } from '../dostavkaVPole';
import type { DostavkaVPoleta } from '../dostavkaVPole';
import { obnoviProduktite } from '../hooks/useVrashtane';
import { inventarOtZapisa, inventarZaZapis, otCyalo } from '../inventarVPole';
import type { InventarVPoleta } from '../inventarVPole';
import { imaPromeni, sley } from '../slivaneNaForma';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';
import { POLETA_NA_TABA, ProduktDanni } from './ProduktDanni';
import type { TabNaDannite } from './ProduktDanni';
import { ProduktNalichnost } from './ProduktNalichnost';
import { ProduktRedaktiraneLenta } from './ProduktRedaktiraneLenta';
import { ProduktSekciya } from './ProduktSekciya';
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './ProduktRedaktirane.css';

/**
 * Полетата, които страницата вече променя. Всяко друго се връща непроменено (Р199).
 * Имената са като тези на грешките от сървъра: по тях отказът намира полето си.
 */
interface Stoynosti extends CeniVPoleta, InventarVPoleta, DostavkaVPoleta {
  name: string;
  description: string;
  shortDescription: string;

  /** Трите таксономични секции (Р230): основните и пълните набори. */
  categoryId: string;
  categoryIds: string[];
  brandId: string;
  brandIds: string[];
  tagIds: string[];
}

function otZapisa(produkt: ProductDetail | null): Stoynosti {
  return {
    name: produkt?.name ?? '',
    description: produkt?.description ?? '',
    shortDescription: produkt?.shortDescription ?? '',
    categoryId: produkt?.categoryId ?? '',

    // Старите записи в кеша може още да нямат наборите: тогава наборът е
    // основната, точно както `null` в заявката значи „само основната“ (Р230).
    categoryIds: produkt ? (produkt.categoryIds ?? [produkt.categoryId]) : [],
    brandId: produkt?.brandId ?? '',
    brandIds: produkt ? (produkt.brandIds ?? [produkt.brandId]) : [],
    tagIds: produkt?.tagIds ?? [],
    price: kamPole(produkt?.pricing?.price ?? null),
    salePrice: kamPole(produkt?.pricing?.salePrice ?? null),
    saleFrom: produkt?.pricing?.saleFrom ?? '',
    saleTo: produkt?.pricing?.saleTo ?? '',
    ...inventarOtZapisa(produkt?.inventory ?? null),
    ...dostavkaOtZapisa(produkt?.shipping ?? null),
  };
}

/** Написаното заедно с онова, спрямо което е писано. */
interface Forma {
  /** Последният приет запис. */
  osnova: Stoynosti;
  stoynosti: Stoynosti;
  /**
   * Рафтът от мига, в който човекът е започнал да сменя количеството; `null`, докато
   * не го е пипал. Не е `osnova.onShelf`: прозорецът се опреснява сам, докато човекът
   * брои, а преброеното е спрямо онова, което е видял (Р205).
   */
  vidyano: number | null;
}

/**
 * След сливането поле може да се окаже скрито, а написано: колега е сменил следенето или
 * количеството вече е точно преброеното. Скритото се връща, каквото е записано, иначе
 * държи страницата „променена“, без да се вижда с какво.
 */
function bezSkriti(produkt: ProductDetail, osnova: Stoynosti, napisani: Stoynosti): Stoynosti {
  // Вече с няколко варианта: „Доставка“ показва само защо е заключена (Р214).
  const stoynosti = produkt.shipping ? napisani : { ...napisani, ...dostavkaOtZapisa(null) };

  if (!stoynosti.trackStock) {
    return {
      ...stoynosti,
      onShelf: osnova.onShelf,
      reason: '',
      lowStockThreshold: osnova.lowStockThreshold,
    };
  }

  return {
    ...stoynosti,
    stockStatus: osnova.stockStatus,
    reason: stoynosti.onShelf === osnova.onShelf ? '' : stoynosti.reason,
  };
}

/**
 * Записът презаписва целия продукт: пропуснато поле се изчиства. Затова всичко, което
 * страницата още не показва, се връща, каквото е дошло. Списъкът е изписан, за да спре
 * билдът, ако `ProductUpdate` получи ново поле.
 *
 * Само цената, инвентарът и доставката са наопаки: непипнати, те не се пращат (Р201, Р208,
 * Р214). Докато страницата стои отворена, колега може да ги е сменил.
 */
function kamZayavka(
  produkt: ProductDetail,
  { osnova, stoynosti, vidyano }: Forma,
): ProductUpdate {
  const { name, description, shortDescription } = stoynosti;

  return {
    name,
    slug: produkt.slug,
    kind: produkt.kind,
    categoryId: stoynosti.categoryId,
    brandId: stoynosti.brandId,
    categoryIds: stoynosti.categoryIds,
    brandIds: stoynosti.brandIds,

    // Серията виси на ОСНОВНАТА марка (Р229): сменена основна без изчистена
    // серия проваля всеки следващ запис с 400, затова тук тя пада сама.
    productSeriesId:
      stoynosti.brandId === produkt.brandId ? produkt.productSeriesId : null,
    shortDescription,
    description,
    metaTitle: produkt.metaTitle,
    metaDescription: produkt.metaDescription,
    manufacturerName: produkt.manufacturerName,
    manufacturerAddress: produkt.manufacturerAddress,
    euResponsibleName: produkt.euResponsibleName,
    euResponsibleAddress: produkt.euResponsibleAddress,
    safetyWarnings: produkt.safetyWarnings,
    engravingAllowed: produkt.engravingAllowed,

    // При изключено гравиране сървърът иска трите празни. Останала стара стойност би
    // спирала всеки запис, а поле, от което да се изчисти, тук няма.
    engravingMaxChars: produkt.engravingAllowed ? produkt.engravingMaxChars : null,
    engravingPrice: produkt.engravingAllowed ? produkt.engravingPrice : null,
    engravingExtraDays: produkt.engravingAllowed ? produkt.engravingExtraDays : null,
    tagIds: stoynosti.tagIds,
    sortOrder: produkt.sortOrder,
    pricing: produkt.pricing && cenaZaZapis(osnova, stoynosti),
    inventory: produkt.inventory && inventarZaZapis(osnova, stoynosti, vidyano),
    shipping: produkt.shipping && dostavkaZaZapis(osnova, stoynosti),
  };
}

/**
 * Двете неща, които сървърът не може да види: нечетимото число и непълната дата. И
 * двете биха стигнали до него като празни, а празно „От“ значи „от сега“ (Р201),
 * празно количество значи „не го пипай“ (Р208), а празно тегло „изчисти го“ (Р214).
 */
function nechetimi(
  { osnova, stoynosti }: Forma,
  stranitsa: HTMLElement,
): Record<string, string> {
  const greshki = greshkiVDostavkata(stoynosti);

  // Без нито една отметка записът е обречен (Р229): сървърът проверява
  // винаги, това тук е само удобството грешката да се види под секцията.
  if (stoynosti.categoryIds.length === 0) {
    greshki['categoryIds'] = 'Избери поне една категория.';
  }

  if (stoynosti.brandIds.length === 0) {
    greshki['brandIds'] = 'Избери поне една марка.';
  }

  for (const pole of ['price', 'salePrice'] as const) {
    if (otPole(stoynosti[pole]) === undefined) {
      greshki[pole] = 'Напиши число, например 65.45.';
    }
  }

  // Без следене двете полета не се виждат и не се пращат.
  if (stoynosti.trackStock) {
    const broyki = otCyalo(stoynosti.onShelf);

    if (broyki === null && !osnova.trackStock) {
      greshki['onShelf'] = 'Преброй бройките на рафта и въведи числото.';
    } else if (broyki == null && stoynosti.onShelf !== osnova.onShelf) {
      greshki['onShelf'] = 'Количеството е цяло число, нула или повече.';
    }

    if (otCyalo(stoynosti.lowStockThreshold) === undefined) {
      greshki['lowStockThreshold'] = 'Прагът е цяло число, нула или повече.';
    }
  }

  for (const pole of stranitsa.querySelectorAll<HTMLInputElement>('input[type="date"]')) {
    if (pole.validity.badInput) {
      greshki[pole.name] = NEPALNA_DATA;
    }
  }

  return greshki;
}

/**
 * Под кое поле стои отказ, който сървърът връща с код, а не по поле: той зависи и от
 * записаното, не само от написаното.
 */
/**
 * Общото съобщение до бутона при спрян запис: грешките на лентата се казват с
 * текста си (секциите са далеч от бутона), останалите — с посоката към таба.
 */
function ObshtoSaobshtenie(greshki: Record<string, string>): string {
  const naLentata = [greshki['categoryIds'], greshki['brandIds']].filter(Boolean);
  const drugi = Object.keys(greshki)
    .some((pole) => pole !== 'categoryIds' && pole !== 'brandIds');

  return [...naLentata, ...(drugi ? ['Провери полетата в „Данни за продукт“.'] : [])]
    .join(' ');
}

const POLE_NA_OTKAZA: Record<string, keyof Stoynosti> = {
  'product.sale_end_passed': 'saleTo',
  'product.sku_taken': 'sku',
  'product.gtin_taken': 'gtin',
  'product.stock_count_required': 'onShelf',
  'product.expected_on_passed': 'expectedOn',
  'product.shipping_class_unknown': 'shippingClassId',
  'stock.changed': 'onShelf',
  'stock.below_reserved': 'onShelf',
  'stock.reason_required': 'reason',
};

interface ProduktRedaktiraneProps {
  /** Нов продукт, и при дублиране: още няма какво да се чете и къде да се запише. */
  isNew?: boolean;
}

/**
 * „Редактиране на продукт“. Работят заглавието, постоянната връзка, двете описания,
 * цената (Р201), инвентарът (Р205–Р210), доставката (Р214) и свързаните продукти (Р212) в
 * „Данни за продукт“ и кутията „Наличност“; другите секции са само вид (Р194) и проработват
 * една по една, всяка със своя задача, от старата форма в `ProduktForm.tsx`.
 */
export function ProduktRedaktirane({ isNew = false }: ProduktRedaktiraneProps) {
  const { id, originalId } = useParams();

  // Друг продукт е друга форма: без ключовете написаното за единия би се сляло със
  // записа на другия.
  return isNew || !id ? (
    <Stranica
      key={originalId ?? 'nov'}
      produkt={null}
      clockOffset={0}
      kopie={originalId !== undefined}
    />
  ) : (
    <SProcheten key={id} id={id} />
  );
}

/** Чака продукта: редакторът започва с текста му, а не с празно. */
function SProcheten({ id }: { id: string }) {
  const zapis = useQuery({
    queryKey: ['produkt', id],
    queryFn: () => vzemiProdukt(id),
  });

  if (zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  // Само когато няма какво да се покаже. Неуспешно ПРЕзареждане не бива да скрие
  // написаното.
  if (!zapis.data) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(
          zapis.error,
          'Такъв продукт няма. Може да е изтрит, докато екранът е бил отворен.',
        )}
      </p>
    );
  }

  return (
    <Stranica
      produkt={zapis.data}
      clockOffset={otmestvane(zapis.data.serverNow, zapis.dataUpdatedAt)}
    />
  );
}

interface StranicaProps {
  produkt: ProductDetail | null;
  /** С колко часовникът на сървъра е пред този на машината, в ms. */
  clockOffset: number;
  /** Маршрутът за копие: записът чака попълването при дублиране (Р231). */
  kopie?: boolean;
}

/** Какво носи навигацията след „Публикуване“ (Р231): показва се под бутона. */
interface SledSazdavane {
  otkaz?: string | null;
  lipsi?: string[];
}

function Stranica({ produkt, clockOffset, kopie = false }: StranicaProps) {
  const kesh = useQueryClient();
  const navigirai = useNavigate();
  const adres = useLocation();
  const { hasPolicy } = useAuth();
  const mozheDaPishe = hasPolicy(POLICIES.catalog);

  // Заедно, не в отделни състояния: сливането чете всичко и трябва да го види от един и
  // същ миг.
  const [forma, setForma] = useState<Forma>(() => {
    const procheteno = otZapisa(produkt);

    return { osnova: procheteno, stoynosti: procheteno, vidyano: null };
  });
  const { osnova, stoynosti } = forma;
  const [tab, setTab] = useState<TabNaDannite>('osnovni');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  // Създаденият продукт (Р231): навигацията тръгва от ефект, не от успеха —
  // предпазителят за промени иначе спира и записаното (Д21).
  const [sazdaden, setSazdaden] = useState<(SledSazdavane & { id: string }) | null>(null);
  const [publikuva, setPublikuva] = useState(false);

  const strana = useRef<HTMLDivElement>(null);

  // `isPending` идва с едно рисуване по-късно и двоен клик го изпреварва.
  const patuva = useRef(false);

  /**
   * Приема запис от сървъра, без да трие написаното (Д20). След запис `izprateni` са
   * пратените стойности: спрямо тях изчистеното от сървъра не е промяна, а написаното,
   * докато заявката е пътувала, е.
   *
   * `prebroyPak` значи, че написаното количество вече се мери с новия рафт: след запис,
   * и след отказ, който го е казал на човека.
   */
  function priemi(
    zapisat: ProductDetail,
    { izprateni, prebroyPak = izprateni !== undefined }: {
      izprateni?: Stoynosti;
      prebroyPak?: boolean;
    } = {},
  ) {
    const novi = otZapisa(zapisat);

    setForma((predishna) => {
      const sleti = bezSkriti(
        zapisat,
        novi,
        sley(izprateni ?? predishna.osnova, predishna.stoynosti, novi),
      );

      return {
        osnova: novi,
        stoynosti: sleti,
        vidyano:
          sleti.onShelf === novi.onShelf
            ? null
            : prebroyPak
              ? (zapisat.inventory?.onShelf ?? null)
              : predishna.vidyano,
      };
    });
  }

  useEffect(() => {
    if (produkt) {
      priemi(produkt);
    }
  }, [produkt]);

  // Новият продукт отива на страницата си винаги, щом create е минал (Р231):
  // през състояние + ефект (Д21) и с `replace`, за да не направи „Назад“
  // втори продукт. Липсите от публикуването пътуват през state на router-а.
  useEffect(() => {
    if (sazdaden) {
      navigirai(`/produkti/${sazdaden.id}`, {
        replace: true,
        state: { otkaz: sazdaden.otkaz ?? null, lipsi: sazdaden.lipsi ?? [] },
      });
    }
  }, [sazdaden, navigirai]);

  const promeneno = imaPromeni(osnova, stoynosti);

  // Какво донесе навигацията след „Публикуване“ на нов продукт (Р231).
  const otNavigaciyata = (adres.state ?? null) as SledSazdavane | null;

  function postavi(promyana: Partial<Stoynosti>) {
    setForma((predishna) => {
      const novi = { ...predishna.stoynosti, ...promyana };

      return {
        ...predishna,
        stoynosti: novi,
        vidyano:
          novi.onShelf === predishna.osnova.onShelf
            ? null
            : (predishna.vidyano ?? otCyalo(predishna.osnova.onShelf) ?? null),
      };
    });

    setPoPoleta((predishni) =>
      Object.fromEntries(Object.entries(predishni).filter(([pole]) => !(pole in promyana))));
  }

  function smeniGreshkata(pole: string, greshka: string | null) {
    setPoPoleta(({ [pole]: _stara, ...drugi }) =>
      greshka ? { ...drugi, [pole]: greshka } : drugi);
  }

  /**
   * Спрян или отказан запис. Бутонът е горе вдясно, а полето може да е извън екрана,
   * затова освен съобщението до бутона и фокусът отива в първото поле с грешка. Ако то
   * е в друг таб на „Данни за продукт“, първо се отваря той.
   */
  function pokazhi(greshki: Record<string, string>, saobshtenie: string) {
    const sGreshka = (koy: TabNaDannite) => POLETA_NA_TABA[koy].some((pole) => pole in greshki);
    const drug = (Object.keys(POLETA_NA_TABA) as TabNaDannite[]).find(sGreshka);

    // `flushSync`, защото датите може да са затворени, а табът скрит: полето трябва
    // вече да се вижда.
    flushSync(() => {
      setPoPoleta(greshki);
      setProblem(saobshtenie);

      if (drug && !sGreshka(tab)) {
        setTab(drug);
      }
    });

    // И отметките: грешката „Избери поне една…“ стои на секция в лентата
    // (`data-greshka`), а там няма друго поле, което да вземе фокуса.
    const poletata = strana.current?.querySelectorAll<HTMLElement>(
      '[aria-invalid="true"], '
      + '[data-greshka] :is([contenteditable="true"], textarea, input[type="checkbox"])',
    );

    [...(poletata ?? [])].find((pole) => !pole.closest('[hidden]'))?.focus();
  }

  function pokazhiOtkaza(greshka: unknown) {
    const greshki = greshkiPoPoleta(greshka);

    // Поле, което страницата още няма, се казва тук: иначе отказът не сочи нищо.
    const drugi = Object.entries(greshki)
      .filter(([pole]) => !(pole in stoynosti))
      .map(([, prichina]) => prichina);

    const obshto = opishiGreshka(
      greshka,
      'Продуктът го няма — някой го е изтрил междувременно.',
    );

    // Отказ без поле, защото зависи и от записаното. Човекът пак трябва да види кое да
    // смени.
    const pole = greshka instanceof ApiError && POLE_NA_OTKAZA[greshka.code ?? ''];

    if (pole) {
      greshki[pole] = obshto;
    }

    pokazhi(greshki, [obshto, ...drugi].join(' '));

    if (produkt && greshka instanceof ApiError && greshka.code === 'stock.changed') {
      void prezaredi(produkt.id);
    }
  }

  /**
   * Рафтът е станал друг, докато човекът е броил (Р205). Написаното остава, но вече се
   * сравнява с новото число, което отказът току-що му е казал.
   */
  async function prezaredi(id: string) {
    try {
      const nov = await vzemiProdukt(id);

      priemi(nov, { prebroyPak: true });
      kesh.setQueryData(['produkt', id], nov);

      // Преброеното се оказва точно новото число: няма какво повече да се брои.
      if (stoynosti.onShelf === otZapisa(nov).onShelf) {
        smeniGreshkata('onShelf', null);
      }
    } catch {
      // Без новото число следващият запис пак ще получи същия отказ. Той и сега стои на
      // екрана, няма какво да се добави.
    }
  }

  const obnovi = useMutation({
    mutationFn: ({ id, telo }: { id: string; telo: ProductUpdate; izprateni: Stoynosti }) =>
      redaktirayProdukt(id, telo),

    // Без мрежа иначе заявката чака мълчаливо и бутонът стои на „Записва…“.
    networkMode: 'always',
    onSuccess: async (rezultat, { izprateni }) => {
      setPoPoleta({});
      priemi(rezultat, { izprateni });

      // След приемането: така ефектът горе вижда вече приетия запис. Часът на сървъра
      // идва със записа и редът под датите е верен веднага.
      kesh.setQueryData(['produkt', rezultat.id], rezultat);

      await obnoviProduktite(kesh, [rezultat.id]);
    },
    onError: pokazhiOtkaza,
    onSettled: () => {
      patuva.current = false;
    },
  });

  function zapishi(zapis: ProductDetail) {
    if (patuva.current || !strana.current) {
      return;
    }

    const greshki = nechetimi(forma, strana.current);

    if (Object.keys(greshki).length > 0) {
      pokazhi(greshki, ObshtoSaobshtenie(greshki));

      return;
    }

    patuva.current = true;
    setProblem(null);
    obnovi.mutate({
      id: zapis.id,
      telo: kamZayavka(zapis, forma),
      izprateni: stoynosti,
    });
  }

  /**
   * „Публикуване“ при нов продукт (Р231, И9): създава го с всичко попълнено,
   * допраща с един PUT онова, което create не приема, и опитва публикуване.
   * При липси продуктът остава чернова и те се показват на страницата му.
   */
  async function publikuvai() {
    if (patuva.current || !strana.current) {
      return;
    }

    const greshki = nechetimi(forma, strana.current);

    if (Object.keys(greshki).length > 0) {
      pokazhi(greshki, ObshtoSaobshtenie(greshki));

      return;
    }

    patuva.current = true;
    setPublikuva(true);
    setProblem(null);

    try {
      const noviyat = await sazdayProdukt({
        name: stoynosti.name,
        slug: null,
        kind: 'Instrument',
        categoryId: stoynosti.categoryId,
        brandId: stoynosti.brandId,
        productSeriesId: null,
        shortDescription: stoynosti.shortDescription || null,
        description: stoynosti.description || null,
        metaTitle: null,
        metaDescription: null,
        manufacturerName: null,
        manufacturerAddress: null,
        euResponsibleName: null,
        euResponsibleAddress: null,
        safetyWarnings: null,
        engravingAllowed: false,
        engravingMaxChars: null,
        engravingPrice: null,
        engravingExtraDays: null,
        tagIds: stoynosti.tagIds,
        sku: stoynosti.sku.trim() || null,
        price: otPole(stoynosti.price) ?? null,
        stock: otCyalo(stoynosti.onShelf) ?? null,
        categoryIds: stoynosti.categoryIds,
        brandIds: stoynosti.brandIds,
      });

      // Оттук продуктът съществува, каквото и да стане после: навигацията
      // към страницата му е безусловна, а неуспехът на стъпките по веригата
      // пътува през state и се чете там (Д21, Р231).
      let posleden = noviyat;
      let otkaz: string | null = null;
      let lipsi: string[] = [];

      try {
        const novaOsnova = otZapisa(noviyat);
        const dopalnenie = kamZayavka(noviyat, {
          osnova: novaOsnova,
          stoynosti,
          vidyano: forma.vidyano,
        });

        // Create не приема промоцията, инвентарните подробности и доставката
        // (сверено с `ProductDtos.cs`): попълнени, те отиват с един PUT.
        if (dopalnenie.pricing || dopalnenie.inventory || dopalnenie.shipping) {
          posleden = await redaktirayProdukt(noviyat.id, dopalnenie);
        }

        posleden = await zadaiStatus(noviyat.id, 'Published');
      } catch (greshka) {
        if (greshka instanceof ApiError && greshka.code === 'product.incomplete') {
          otkaz = greshka.message;
          lipsi = Object.values(greshka.errors ?? {}).flat();
        } else {
          otkaz = opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.');
        }
      }

      // Формата приема записа преди навигацията: иначе предпазителят за
      // незаписани промени спира и записаното (Д21).
      setPoPoleta({});
      priemi(posleden, { izprateni: stoynosti });
      kesh.setQueryData(['produkt', posleden.id], posleden);
      await obnoviProduktite(kesh, [posleden.id]);
      setSazdaden({ id: posleden.id, otkaz, lipsi });
    } catch (greshka) {
      // Create е отказан: грешките по полета се показват по заварения ред.
      pokazhiOtkaza(greshka);
    } finally {
      patuva.current = false;
      setPublikuva(false);
    }
  }

  return (
    <div className="prod-strana" ref={strana}>
      <PazachNaPromenite dirty={promeneno} />

      <header className="prod-strana__glava">
        <h1 className="prod-strana__zaglavie">
          {produkt ? 'Редактиране на продукт' : 'Добавяне на нов продукт'}
        </h1>

        {/* При нов продукт връзката би водила към същата страница. Истинска връзка, а не
            `window.open`: него браузърът може да го спре. */}
        {produkt && mozheDaPishe && (
          <Link
            to="/produkti/nov"
            target="_blank"
            rel="noopener"
            className="prod-strana__hapche"
          >
            Добавяне на нов продукт
          </Link>
        )}
      </header>

      <div className="prod-strana__koloni">
        <div className="prod-strana__lyavo">
          <div className="prod-strana__ime">
            <label className="sr" htmlFor="ime-na-produkta">
              Име на продукта
            </label>
            <input
              id="ime-na-produkta"
              className="forma__vhod prod-strana__ime-pole"
              type="text"
              placeholder="Име на продукта"
              maxLength={200}
              readOnly={!mozheDaPishe}
              value={stoynosti.name}
              aria-invalid={poPoleta['name'] ? true : undefined}
              aria-describedby={poPoleta['name'] ? 'ime-na-produkta-greshka' : undefined}
              onChange={(event) => postavi({ name: event.target.value })}
            />
            <Greshka id="ime-na-produkta-greshka" text={poPoleta['name']} />

            {produkt && <PostoyannaVrazka produkt={produkt} />}
          </div>

          <ProduktSekciya title="Описание на продукта" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['description']}>
              <VizualenRedaktor
                label="Описание на продукта"
                value={stoynosti.description}
                saved={osnova.description}
                onChange={(description) => postavi({ description })}
                tall
                editable={mozheDaPishe}
              />
              <Greshka text={poPoleta['description']} />
            </div>
          </ProduktSekciya>

          <ProduktSekciya title="Кратко описание на продукта" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['shortDescription']}>
              <VizualenRedaktor
                label="Кратко описание на продукта"
                value={stoynosti.shortDescription}
                saved={osnova.shortDescription}
                onChange={(shortDescription) => postavi({ shortDescription })}
                editable={mozheDaPishe}
              />
              <Greshka text={poPoleta['shortDescription']} />
            </div>
          </ProduktSekciya>

          {/* Само заглавието: на образеца секцията е свита и съдържанието ѝ не се
              вижда. */}
          <ProduktSekciya title="SEO" />

          <ProduktDanni
            product={produkt}
            clockOffset={clockOffset}
            tab={tab}
            onTabChange={setTab}
            values={stoynosti}
            saved={osnova}
            errors={poPoleta}
            editable={mozheDaPishe}
            onChange={postavi}
            onErrorChange={smeniGreshkata}
          />
        </div>

        <ProduktRedaktiraneLenta
          produkt={produkt}
          clockOffset={clockOffset}
          canWrite={mozheDaPishe}
          stock={produkt && <ProduktNalichnost product={produkt} seesStock={mozheDaPishe} />}
          taksonomii={{
            categoryId: stoynosti.categoryId,
            categoryIds: stoynosti.categoryIds,
            brandId: stoynosti.brandId,
            brandIds: stoynosti.brandIds,
            tagIds: stoynosti.tagIds,
          }}
          onTaksonomii={postavi}
          taksonomiiGreshki={{
            categoryIds: poPoleta['categoryIds'],
            brandIds: poPoleta['brandIds'],
          }}
          update={
            mozheDaPishe
            && (produkt ? (
              <button
                type="button"
                className="forma__but forma__but--glaven"
                disabled={!promeneno || obnovi.isPending}
                // Както при „Отказ“ под датите: инак съобщението за непълна дата избутва
                // бутона изпод мишката и кликът се губи.
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => zapishi(produkt)}
              >
                {obnovi.isPending ? 'Записва…' : 'Обновяване'}
              </button>
            ) : (
              // Нов продукт (И9): няма какво да „обновиш“, преди продуктът да
              // съществува. На маршрута за копие бутонът чака дублирането.
              <button
                type="button"
                className="forma__but forma__but--glaven"
                disabled={kopie || publikuva}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => void publikuvai()}
              >
                {publikuva ? 'Публикува…' : 'Публикуване'}
              </button>
            ))
          }
          notes={
            <>
              {/* Празен, но в страницата: екранният четец съобщава промяна в елемент,
                  който вече е бил там. */}
              <p className="prod-strana__podskazka prod-strana__uspeh" role="status">
                {obnovi.isSuccess && !promeneno ? 'Записано.' : ''}
              </p>

              {problem && (
                <p className="forma__greshka" role="alert">
                  {problem}
                </p>
              )}

              {produkt && otNavigaciyata?.otkaz && (
                // Донесеното от „Публикуване“ на новия продукт (Р231): отказът
                // на веригата, с липсите — както ги показва `product.incomplete`.
                <div role="alert">
                  <p className="forma__greshka">{otNavigaciyata.otkaz}</p>

                  {(otNavigaciyata.lipsi?.length ?? 0) > 0 && (
                    <ul className="prod-strana__lipsi">
                      {otNavigaciyata.lipsi!.map((lipsa) => (
                        <li key={lipsa}>{lipsa}</li>
                      ))}
                    </ul>
                  )}
                </div>
              )}

              {!produkt && kopie && (
                <p className="prod-strana__podskazka">
                  Копието ще може да се запише, когато проработи попълването при дублиране.
                </p>
              )}
            </>
          }
        />
      </div>
    </div>
  );
}

function Greshka({ id, text }: { id?: string; text: string | undefined }) {
  return text ? (
    <p className="forma__greshka" id={id}>
      {text}
    </p>
  ) : null;
}

/** Записаният адрес, не написаното в полето: по него страницата се отваря сега. */
function PostoyannaVrazka({ produkt: { slug, status } }: { produkt: ProductDetail }) {
  const adres = kamProdukt(slug);

  return (
    <p className="prod-strana__adres">
      Постоянна връзка:
      {imaStranicaVMagazina(status) ? (
        <a className="prod-strana__link" href={adres} target="_blank" rel="noopener">
          {adres}
        </a>
      ) : (
        <span className="prod-strana__link">{adres}</span>
      )}
      <button type="button" className="prod-strana__hapche prod-strana__hapche--malko" inert>
        Редактиране
      </button>
    </p>
  );
}
