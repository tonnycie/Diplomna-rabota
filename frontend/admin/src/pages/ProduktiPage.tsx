import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useLocation, useNavigate, useNavigationType, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { napishiAdresa, prochetiAdresa } from '../adresNaProduktite';
import type { ProductLinkState } from '../adresNaProduktite';
import { kogaDen, kogaPalno } from '../api/audit';
import { opishiGreshka } from '../api/greshki';
import {
  broyProdukti,
  bukvaNaVid,
  cenoviObhvat,
  imeNaSastoyanie,
  imeNaSeoSastoyanie,
  imeNaVidProdukt,
  PO_SHABLON,
  PODREDBA_PRODUKTI,
  SASTOYANIYA_PRODUKTI,
  tarsiProdukti,
  V_KOSHCHETO,
  vzemiBroyachite,
} from '../api/produkti';
import type { ProductCounts, ProductListItem } from '../api/produkti';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { EksportImportProzorec } from '../components/eksport-import/EksportImportProzorec';
import type { EksportImportTab } from '../components/eksport-import/EksportImportProzorec';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { TarsachkaNaProdukti } from '../components/TarsachkaNaProdukti';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { ProduktDeystviya } from './ProduktDeystviya';
import { izbraniBezDeystvie, PRAZNI_FILTRI, ProduktiFiltri } from './ProduktiFiltri';
import type { PendingFilterValues } from './ProduktiFiltri';
import { Izbrani, MASOVO_REDAKTIRANE, ProduktiMasovo } from './ProduktiMasovo';
import type { BulkAction } from './ProduktiMasovo';
import './Produkti.css';

/** Колко продукта има на страница, преди служителят да е избрал (Р172). */
const PRODUKTI_NA_STRANICA = 100;

/** Етикети в реда, преди „+N“. Останалите са в подсказката (Р172). */
const ETIKETI_V_REDA = 3;

/** Състоянията, които адресът може да носи. Всяко друго се чете като празно. */
const POZNATI_SASTOYANIYA = [...SASTOYANIYA_PRODUKTI.map((edno) => edno.kod), V_KOSHCHETO];

const SKRITI = 'Hidden';
const IZCHERPANI = 'Discontinued';

/**
 * Редът под заглавието (Р175, Р176, Р178, Р224): по един таб за всяко
 * състояние, за да се вижда къде е отишъл върнатият от кошчето. Редките —
 * „Скрити“, „Очакващи преглед“ и „Насрочени“ — не стоят винаги: виж `tabove`
 * в екрана.
 */
const SASTOYANIYA_V_REDA: {
  status: string;
  ime: string;
  broyach: keyof ProductCounts;

  /** Празният таб на рядко състояние само заема място: показва се при нужда. */
  ryadko?: boolean;
}[] = [
  { status: '', ime: 'Всички продукти', broyach: 'all' },
  { status: 'Published', ime: 'Публикувани', broyach: 'published' },
  { status: 'Draft', ime: 'Чернови', broyach: 'drafts' },
  { status: 'PendingReview', ime: 'Очакващи преглед', broyach: 'pendingReview', ryadko: true },
  { status: 'Scheduled', ime: 'Насрочени', broyach: 'scheduled', ryadko: true },
  { status: SKRITI, ime: 'Скрити', broyach: 'hidden', ryadko: true },
  { status: IZCHERPANI, ime: 'Изчерпани', broyach: 'discontinued' },
  { status: V_KOSHCHETO, ime: 'Кошче', broyach: 'trashed' },
];

/**
 * Пътува със самата навигация, вместо да чисти филтрите при клика: рутерът
 * сменя адреса малко след него и помежду им тръгва излишна заявка — без
 * филтри, но още със старото търсене.
 */
const BEZ_FILTRI = { resetFilters: true };

/** Дълъг текст с многоточие; целият е в подсказката. */
function Otryazan({ tekst }: { tekst: string }) {
  return (
    <span className="prod-otryazan" title={tekst}>
      {tekst}
    </span>
  );
}

/** Останалите след показаното. Стои извън отрязания текст, за да се вижда. */
function Oshte({ broy }: { broy: number }) {
  return broy > 0 ? <span className="prod-varianti"> +{broy}</span> : null;
}

const KOLONA_SNIMKA = 'snimka';
const KOLONA_MARKA = 'brand';

/**
 * Колоните с отметка (Р172). Един списък за двете: редът тук е редът на
 * отметките в настройките и на колоните в таблицата. `visible` е
 * подразбирането, преди служителят да е избирал.
 *
 * „Продукт“ не е тук: ред без име не казва за кой продукт е.
 */
const KOLONI: (TableColumn<ProductListItem> & { visible: boolean })[] = [
  {
    key: KOLONA_SNIMKA,
    header: 'Изображение',
    visible: true,
    render: (red) =>
      red.mainImageMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.mainImageMediaAssetId}/thumb`}
          alt=""
          width={40}
          height={40}
          loading="lazy"
        />
      ) : (
        // Квадратче на мястото на снимката: ред без изображение иначе
        // мести съседните колони и таблицата подскача.
        <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
      ),
  },
  {
    key: 'sku',
    header: 'Код',
    visible: true,
    render: (red) =>
      red.firstSku === null ? (
        '—'
      ) : (
        <>
          <Otryazan tekst={red.firstSku} />
          <Oshte broy={red.skuCount - 1} />
        </>
      ),
  },
  {
    key: PODREDBA_PRODUKTI.stock,
    header: 'Наличност',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) =>
      // Без следене `totalStock` е 0, но продуктът може и да се продава (Р207).
      !red.tracksStock ? (
        <span className="prod-varianti">не се следи</span>
      ) : (
        <span className={red.belowThreshold ? 'prod-nalichnost--nisko' : undefined}>
          {red.totalStock}
          {/* Броят варианти стои до наличността, а не в своя колона: „12 в 6
              варианта“ е едно изречение, което редакторът чете наведнъж. */}
          {red.variantCount > 1 && (
            <span className="prod-varianti"> в {red.variantCount} варианта</span>
          )}
        </span>
      ),
  },
  {
    key: PODREDBA_PRODUKTI.price,
    header: 'Цена',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) => cenoviObhvat(red),
  },
  {
    key: 'categoryName',
    header: 'Категория',
    visible: true,
    render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.categoryName}</span>,
  },
  {
    key: 'tags',
    header: 'Етикети',
    visible: true,
    render: (red) =>
      red.tagNames.length === 0 ? (
        '—'
      ) : (
        <span title={red.tagNames.join(', ')}>
          <span className="prod-otryazan">
            {red.tagNames.slice(0, ETIKETI_V_REDA).join(', ')}
          </span>
          <Oshte broy={red.tagNames.length - ETIKETI_V_REDA} />
        </span>
      ),
  },
  {
    key: PODREDBA_PRODUKTI.createdAt,
    header: 'Дата',
    visible: true,
    sortable: true,
    render: (red) => <span title={kogaPalno(red.createdAt)}>{kogaDen(red.createdAt)}</span>,
  },
  {
    key: 'seoStatus',
    header: 'SEO състояние',
    visible: true,
    render: (red) => imeNaSeoSastoyanie(red),
  },
  {
    key: KOLONA_MARKA,
    header: 'Марка',
    visible: true,
    render: (red) => <Otryazan tekst={red.brandName} />,
  },
  {
    key: 'kind',
    header: 'Тип',
    visible: true,
    render: (red) => (
      <abbr className="prod-vid" title={imeNaVidProdukt(red.kind)}>
        {bukvaNaVid(red.kind)}
      </abbr>
    ),
  },
  {
    key: PODREDBA_PRODUKTI.status,
    header: 'Състояние',
    visible: true,
    sortable: true,
    render: (red) => (
      <span className={`prod-sastoyanie prod-sastoyanie--${red.status.toLowerCase()}`}>
        {imeNaSastoyanie(red.status)}
      </span>
    ),
  },
  {
    key: 'seoTitle',
    header: 'SEO заглавие',
    visible: false,
    render: (red) => <Otryazan tekst={red.metaTitle || PO_SHABLON} />,
  },
  {
    key: 'seoDescription',
    header: 'SEO описание',
    visible: false,
    render: (red) => <Otryazan tekst={red.metaDescription || PO_SHABLON} />,
  },
];

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(KOLONI, PRODUKTI_NA_STRANICA);

/** Връзката с името: там отива фокусът, когато редът с действието изчезне. */
function idNaImeto(produkt: string): string {
  return `produkt-${produkt}`;
}

/**
 * Името, а под него редът с действията (Р179). Марката под името стои само
 * докато няма своя колона.
 */
function kolonaProdukt(
  markataEVKolona: boolean,
  sastoyanieNaVrazkata: ProductLinkState,
  deystviya: (red: ProductListItem) => ReactNode,
): TableColumn<ProductListItem> {
  return {
    key: PODREDBA_PRODUKTI.name,
    header: 'Продукт',
    sortable: true,
    render: (red) => {
      const podImeto = (markataEVKolona ? [red.seriesName] : [red.brandName, red.seriesName])
        .filter(Boolean)
        .join(' · ');

      return (
        <div className="prod-ime">
          <Link
            id={idNaImeto(red.id)}
            to={`/produkti/${red.id}`}
            state={sastoyanieNaVrazkata}
            className="tabl__vrazka"
          >
            {red.name}
          </Link>
          {podImeto && <span className="prod-ime__red">{podImeto}</span>}
          {deystviya(red)}
        </div>
      );
    },
  };
}

export function ProduktiPage() {
  const { hasRole, user } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  // Прозорецът „Експорт / Импорт“: null значи затворен, инак табът, с който
  // се отваря — „Експортиране“ и „Импортиране“ са два входа към едно място.
  const [eksportImport, setEksportImport] = useState<EksportImportTab | null>(null);

  const navigirai = useNavigate();
  const adres = useLocation();
  const vidNaNavigaciyata = useNavigationType();
  const [parametri] = useSearchParams();

  // Търсеното и състоянието са в адреса (Р175), останалото е в паметта.
  const { search: tarsene, status: sastoyanie } = prochetiAdresa(parametri, POZNATI_SASTOYANIYA);

  const [filtri, setFiltri] = useState(PRAZNI_FILTRI);
  const [bezDeystvie, setBezDeystvie] = useState<PendingFilterValues>({});
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [izgled, setIzgled] = useIzgled('produkti', user?.id, PODRAZBIRAN_IZGLED);
  const [masovo, setMasovo] = useState<BulkAction>('');
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [posledenRed, setPosledenRed] = useState<{ id: string; myasto: number } | null>(null);
  const tekushtTabRef = useRef<HTMLAnchorElement>(null);
  const [predishen, setPredishen] = useState({ klyuch: adres.key, tarsene, sastoyanie });

  // При рендирането, не в `useEffect`: той се изпълнява след първата заявка,
  // тоест тя тръгва със старата страница и старите филтри. Сравнява се ключът
  // на навигацията, защото клик върху вече избраното състояние не сменя адреса,
  // а трябва да изчисти филтрите.
  if (adres.key !== predishen.klyuch) {
    // „Назад“ не чисти: човекът се връща, не избира наново.
    const chisti = vidNaNavigaciyata !== 'POP' && adres.state?.resetFilters === true;

    setPredishen({ klyuch: adres.key, tarsene, sastoyanie });
    setSaobshtenie(null);
    setProblem(null);
    setPosledenRed(null);

    if (chisti) {
      setFiltri(PRAZNI_FILTRI);
      setBezDeystvie({});
      setMasovo('');
      setOtmetnati([]);
    }

    if (chisti || tarsene !== predishen.tarsene || sastoyanie !== predishen.sastoyanie) {
      setPage(1);
    }
  }

  // Всичко, от което зависи списъкът. Видимите колони ги няма нарочно: полетата
  // им идват винаги и отметката не праща заявка (Р172). Няма ги и менютата без
  // действие (Р174).
  const klyuch = ['produkti', tarsene, filtri, sastoyanie, sort, desc, page, izgled.pageSize];

  // Изборът е за точно този списък (Р174). Смени ли се той по какъвто и да е
  // път, и от „Назад“, избраното вече не е пред очите на човека и не бива да се
  // премести. Един ключ вместо чистене във всеки обработчик: забравеният би
  // местил невидими продукти.
  const spisak = JSON.stringify(klyuch);
  const [predishenSpisak, setPredishenSpisak] = useState(spisak);

  if (spisak !== predishenSpisak) {
    setPredishenSpisak(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () =>
      tarsiProdukti({
        search: tarsene,
        categoryId: filtri.categoryId,

        // Винаги: филтър по „Писалки“, който не показва онова в „Писалки /
        // Lamy“, лъже всеки път, когато дървото има повече от едно ниво.
        includeSubcategories: true,
        brandId: filtri.brandId,
        tagId: '',
        kind: '',
        status: sastoyanie,
        lowStock: '',
        sort,
        desc,
        page,
        pageSize: izgled.pageSize,
      }),
    placeholderData: (predishni) => predishni,
  });

  // Не зависят от търсенето и филтрите. Ключът започва с „produkti“, за да се
  // обновят заедно със списъка след всеки запис.
  const { data: broyachi } = useQuery({
    queryKey: ['produkti', 'broyachi'],
    queryFn: vzemiBroyachite,
  });

  // Рядкото състояние с празен таб само заема място. Избрано от менюто
  // обаче, то се показва и при нула: иначе в реда няма отбелязан таб.
  const tabove = SASTOYANIYA_V_REDA.filter(
    ({ status, broyach, ryadko }) =>
      !ryadko || sastoyanie === status || (broyachi && broyachi[broyach] > 0),
  );

  // Изпразнената последна страница вече не съществува — преместени или върнати
  // са всичките ѝ редове. Без това списък с още сто продукта би казал, че е
  // празен. Празният списък е с нула страници, а първата съществува винаги.
  if (data && !isPlaceholderData && page > Math.max(1, data.pages)) {
    setPage(Math.max(1, data.pages));
  }

  /** Съобщението стои до следващото действие на човека. */
  function kamStranica(nomer: number) {
    setPage(nomer);
    setSaobshtenie(null);
    setProblem(null);
    setPosledenRed(null);
  }

  /** Подредбата се сменя на сървъра; същият бутон втори път обръща посоката. */
  function podredi(poKoya: string) {
    if (poKoya === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(poKoya);
      setDesc(false);
    }

    kamStranica(1);
  }

  /** Към адрес на списъка. Същият адрес не става втори запис в историята. */
  function kamAdres(nov: string, state?: typeof BEZ_FILTRI) {
    navigirai(nov, { state, replace: nov === `${adres.pathname}${adres.search}` });
  }

  function pokazhiKolona(kolona: string, vidima: boolean) {
    setIzgled({ ...izgled, columns: { ...izgled.columns, [kolona]: vidima } });

    // Подредба по колона, която я няма, изглежда като объркан списък, а
    // бутонът, който я сменя, е скрит заедно с колоната.
    if (!vidima && kolona === sort) {
      setSort(null);
      setDesc(false);
      kamStranica(1);
    }
  }

  function smeniBroya(pageSize: number) {
    setIzgled({ ...izgled, pageSize });
    kamStranica(1);
  }

  const redove = data?.items ?? [];

  /** Краят на действие от реда: или съобщение, или отказ. */
  function priklyuchi(id: string, dobre: string | null, otkaz: string | null) {
    setSaobshtenie(dobre);
    setProblem(otkaz);
    setPosledenRed({ id, myasto: redove.findIndex((red) => red.id === id) });
  }

  // Редът с действието изчезва след него и отнася фокуса със себе си, а човек с
  // клавиатура би започнал от началото на страницата. Отива на същия ред, докато
  // го има, после на онзи, който е дошъл на мястото му, а в празен списък — на
  // избрания таб. Фокус, който вече е другаде, не се мести.
  useEffect(() => {
    if (!posledenRed) {
      return;
    }

    const ostava = data?.items.some((red) => red.id === posledenRed.id) ?? false;

    if (document.activeElement === document.body) {
      const naMyastoto = data?.items[Math.min(posledenRed.myasto, data.items.length - 1)];
      const kam = ostava ? posledenRed.id : naMyastoto?.id;

      (kam ? document.getElementById(idNaImeto(kam)) : tekushtTabRef.current)?.focus();
    }

    if (!ostava) {
      setPosledenRed(null);
    }
  }, [posledenRed, data]);

  const columns: TableColumn<ProductListItem>[] = KOLONI.filter(
    (kolona) => izgled.columns[kolona.key],
  );

  const sastoyanieNaVrazkata: ProductLinkState = { list: `${adres.pathname}${adres.search}` };

  // „Продукт“ стои след снимката, а без нея е първа.
  columns.splice(
    izgled.columns[KOLONA_SNIMKA] ? 1 : 0,
    0,
    kolonaProdukt(izgled.columns[KOLONA_MARKA] ?? false, sastoyanieNaVrazkata, (red) => (
      <ProduktDeystviya
        product={red}
        canWrite={mozheDaPishe}
        linkState={sastoyanieNaVrazkata}
        onDone={(dobre) => priklyuchi(red.id, dobre, null)}
        onError={(greshka) =>
          priklyuchi(red.id, null, opishiGreshka(greshka, 'Продуктът го няма.'))
        }
      />
    )),
  );

  // В кошчето няма масово действие, затова няма и какво да се отмята.
  const mozheMasovo = mozheDaPishe && sastoyanie !== V_KOSHCHETO;

  // Само каквото човекът вижда: докато новите редове пътуват, на екрана стоят
  // старите, а и колега може да е преместил някой от отметнатите.
  const izbrani = redove
    .filter((red) => red.status !== V_KOSHCHETO && otmetnati.includes(red.id))
    .map((red) => red.id);

  const oshteBezDeystvie = [
    ...(mozheMasovo && masovo === 'redaktirane' ? [MASOVO_REDAKTIRANE] : []),
    ...izbraniBezDeystvie(bezDeystvie),
  ];

  const imaFiltri = filtri.categoryId !== '' || filtri.brandId !== '';

  let prazno = {
    title: 'Няма продукти',
    hint: 'Изчисти филтрите или добави първия продукт.',
  };

  if (error) {
    prazno = {
      title: 'Списъкът не се зареди',
      hint: 'Опресни страницата. Ако пак не стане, провери дали API-то работи.',
    };
  } else if (isPending || isPlaceholderData) {
    // И при стар празен списък: „Няма продукти“ за дума, чийто отговор още
    // пътува, е невярно.
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (tarsene) {
    prazno = {
      title: `Няма продукти по „${tarsene}“.`,
      hint: 'Провери думата или изчисти търсенето и филтрите.',
    };
  } else if (sastoyanie === IZCHERPANI && !imaFiltri) {
    prazno = {
      title: 'Няма изчерпани продукти',
      hint: 'Тук отиват продуктите, които не могат да се изтрият, защото са поръчвани или имат движение в склада.',
    };
  } else if (sastoyanie === V_KOSHCHETO && !imaFiltri) {
    prazno = {
      title: 'Кошчето е празно',
      hint: 'Преместените тук продукти не се виждат в магазина и могат да се върнат.',
    };
  }

  return (
    <>
    <DataTablePage
      settings={
        <NastroykiNaIzgleda
          columns={KOLONI}
          view={izgled}
          pageSizeLabel="Брой продукти на страница"
          onColumnToggle={pokazhiKolona}
          onPageSizeChange={smeniBroya}
        />
      }
      title="Продукти"
      titleActions={
        mozheDaPishe && (
          <>
            <Link to="/produkti/nov" className="tabl__butone">
              Добавяне на нов продукт
            </Link>

            {/* Двата входа към прозореца „Експорт / Импорт“ (задача
                „Експорт/импорт“) — както при WooCommerce, до „Добави продукт“. */}
            <button
              type="button"
              className="tabl__butone"
              onClick={() => setEksportImport('import')}
            >
              Импортиране
            </button>
            <button
              type="button"
              className="tabl__butone"
              onClick={() => setEksportImport('eksport')}
            >
              Експортиране
            </button>
          </>
        )
      }
      statusBar={
        <div className="prod-red">
          <nav className="prod-red__sastoyaniya" aria-label="Продукти по състояние">
            {tabove.map(({ status, ime, broyach }) => (
              // Чисти и търсенето, и филтрите: иначе „Всички продукти (300)“
              // отваря двайсет реда и числото лъже.
              <Link
                key={ime}
                ref={status === sastoyanie ? tekushtTabRef : undefined}
                to={napishiAdresa({ search: '', status })}
                state={BEZ_FILTRI}
                className="prod-red__vrazka"
                aria-current={status === sastoyanie ? 'page' : undefined}
              >
                {ime}
                {broyachi && ` (${broyachi[broyach]})`}
              </Link>
            ))}
          </nav>

          <TarsachkaNaProdukti
            sort={sort}
            desc={desc}
            list={`${adres.pathname}${adres.search}`}
            onLoadAll={(duma) => kamAdres(napishiAdresa({ search: duma, status: '' }), BEZ_FILTRI)}
          />
        </div>
      }
      filters={
        <div className="prod-menyuta">
          {mozheMasovo && (
            <ProduktiMasovo
              action={masovo}
              onActionChange={setMasovo}
              selected={izbrani}
              onMoved={({ moved, skipped }) => {
                setOtmetnati([]);
                setMasovo('');
                setProblem(null);
                setSaobshtenie(
                  skipped === 0
                    ? `Преместени в кошчето: ${moved}.`
                    : `Преместени в кошчето: ${moved}. Пропуснати: ${skipped}, вече ги няма или са в кошчето.`,
                );
              }}
              onError={(greshka) => {
                setSaobshtenie(null);
                setProblem(opishiGreshka(greshka));
              }}
            />
          )}

          <ProduktiFiltri
            filters={filtri}
            onFiltersChange={(novi) => {
              setFiltri(novi);
              kamStranica(1);
            }}
            // Кошчето не е в менюто, затова там то стои на „без филтър“.
            status={sastoyanie === V_KOSHCHETO ? '' : sastoyanie}
            onStatusChange={(status) => kamAdres(napishiAdresa({ search: tarsene, status }))}
            pending={bezDeystvie}
            onPendingChange={setBezDeystvie}
          />
        </div>
      }
      resultsNote={
        <div className="prod-belezhki">
          {mozheMasovo && <Izbrani broy={izbrani.length} onClear={() => setOtmetnati([])} />}

          <p className="prod-bez-deystvie" role="status">
            {oshteBezDeystvie.length > 0 && `Още без действие: ${oshteBezDeystvie.join(', ')}.`}
          </p>

          {tarsene && (
            <p className="prod-rezultati">
              Резултати за „{tarsene}“
              <button
                type="button"
                className="prod-tih-but"
                onClick={() => kamAdres(napishiAdresa({ search: '', status: sastoyanie }))}
              >
                <span aria-hidden="true">✕</span> Изчисти
              </button>
            </p>
          )}

          {/* Празният елемент стои винаги: екранният четец чете промяна в
              област, която вече е била на страницата. */}
          <p className="prod-saobshtenie" role="status">
            {saobshtenie}
          </p>

          {problem && (
            <p className="forma__greshka" role="alert">
              {problem}
            </p>
          )}
        </div>
      }
      // Докато няма отговор, няма и брой: „0 продукта“ би било невярно.
      totalLabel={(broy) => (data ? broyProdukti(broy) : '')}
      columns={columns}
      rows={redove}
      rowId={(red) => red.id}
      rowLabel={(red) => red.name}
      sortKey={sort}
      sortAsc={!desc}
      onSort={podredi}
      selectable={mozheMasovo}
      selected={izbrani}
      onSelectedChange={(ida) => {
        setOtmetnati(ida);
        setSaobshtenie(null);
        setProblem(null);
      }}
      // Числата под таблицата са на отговора, който се вижда: докато новата
      // страница пътува, старите редове стоят със своята големина.
      page={data?.page ?? page}
      pageSize={data?.pageSize ?? izgled.pageSize}
      total={data?.total ?? 0}
      onPageChange={kamStranica}
      emptyTitle={prazno.title}
      emptyHint={prazno.hint}
    />

    {mozheDaPishe && (
      <EksportImportProzorec
        otvoren={eksportImport !== null}
        nachalenTab={eksportImport ?? 'eksport'}
        onZatvori={() => setEksportImport(null)}
      />
    )}
    </>
  );
}
