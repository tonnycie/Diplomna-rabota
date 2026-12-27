import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { spisakOt } from '../adresNaProduktite';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, tarsiMarki, vzemiSeriite } from '../api/marki';
import {
  imeNaSastoyanie,
  publikuvayProdukt,
  redaktirayProdukt,
  sazdayProdukt,
  skriyProdukt,
  V_KOSHCHETO,
  VIDOVE_PRODUKTI,
  vzemiProdukt,
} from '../api/produkti';
import type { ProductDetail, ProductUpdate } from '../api/produkti';
import { tarsiTagove } from '../api/tagove';
import { vzemiVariantite } from '../api/varianti';
import type { VariantItem } from '../api/varianti';
import { Pole } from '../components/Pole';
import { PODSKAZKA_ZA_HTML, RedaktorNaTekst } from '../components/RedaktorNaTekst';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { obnoviProduktite, useVrashtane } from '../hooks/useVrashtane';
import { imaPromeni, sley } from '../slivaneNaForma';
import { ProduktGaleriya } from './ProduktGaleriya';
import { ProduktSavmestimost } from './ProduktSavmestimost';
import { ProduktSpecifikacii } from './ProduktSpecifikacii';
import { ProduktVarianti } from './ProduktVarianti';
import './Produkti.css';
import './TaksonomiyaForma.css';

interface Stoynosti {
  name: string;
  slug: string;
  kind: string;
  categoryId: string;
  brandId: string;
  productSeriesId: string;
  shortDescription: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  manufacturerName: string;
  manufacturerAddress: string;
  euResponsibleName: string;
  euResponsibleAddress: string;
  safetyWarnings: string;
  engravingAllowed: boolean;
  engravingMaxChars: string;
  engravingPrice: string;
  engravingExtraDays: string;
  tagIds: string[];

  /** Полетата на първия вариант. Само при създаване (Р40). */
  sku: string;
  price: string;
  stock: string;
}

const PRAZEN: Stoynosti = {
  name: '',
  slug: '',
  kind: 'Instrument',
  categoryId: '',
  brandId: '',
  productSeriesId: '',
  shortDescription: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  manufacturerName: '',
  manufacturerAddress: '',
  euResponsibleName: '',
  euResponsibleAddress: '',
  safetyWarnings: '',
  engravingAllowed: false,
  engravingMaxChars: '',
  engravingPrice: '',
  engravingExtraDays: '',
  tagIds: [],
  sku: '',
  price: '',
  stock: '0',
};

function otZapisa(zapis: ProductDetail): Stoynosti {
  return {
    name: zapis.name,
    slug: zapis.slug,
    kind: zapis.kind,
    categoryId: zapis.categoryId,
    brandId: zapis.brandId,
    productSeriesId: zapis.productSeriesId ?? '',
    shortDescription: zapis.shortDescription,
    description: zapis.description,
    metaTitle: zapis.metaTitle ?? '',
    metaDescription: zapis.metaDescription ?? '',
    manufacturerName: zapis.manufacturerName,
    manufacturerAddress: zapis.manufacturerAddress,
    euResponsibleName: zapis.euResponsibleName ?? '',
    euResponsibleAddress: zapis.euResponsibleAddress ?? '',
    safetyWarnings: zapis.safetyWarnings ?? '',
    engravingAllowed: zapis.engravingAllowed,
    engravingMaxChars: zapis.engravingMaxChars === null ? '' : String(zapis.engravingMaxChars),
    engravingPrice: zapis.engravingPrice === null ? '' : String(zapis.engravingPrice),
    engravingExtraDays:
      zapis.engravingExtraDays === null ? '' : String(zapis.engravingExtraDays),
    tagIds: zapis.tagIds,
    sku: '',
    price: '',
    stock: '0',
  };
}

/** Оригиналът, прочетен заедно с вариантите си. */
interface Kopie {
  original: ProductDetail;
  varianti: VariantItem[];
}

const NAY_DALGO_IME = 200;
const KRAY_NA_KOPIETO = '-Копие';

/**
 * Данните на оригинала с три разлики (Р180): името казва, че е копие, а адресът
 * и артикулният номер са празни, защото са уникални в целия магазин. Дългото име
 * се реже отпред, за да остане краят му.
 */
function zaKopie({ original, varianti }: Kopie): Stoynosti {
  const edinstven = varianti.length === 1 ? varianti[0] : undefined;

  return {
    ...otZapisa(original),
    name: original.name.slice(0, NAY_DALGO_IME - KRAY_NA_KOPIETO.length) + KRAY_NA_KOPIETO,
    slug: '',
    ...(edinstven && { price: String(edinstven.price), stock: String(edinstven.stock) }),
  };
}

function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

function chislo(stoynost: string): number | null {
  const izchisteno = stoynost.trim().replace(',', '.');

  if (izchisteno.length === 0) {
    return null;
  }

  const kato = Number(izchisteno);

  return Number.isFinite(kato) ? kato : null;
}

/** Тялото на записа: едно за „Запази“, за „Публикувай“ и за новия продукт. */
function kamZayavka(stoynosti: Stoynosti): ProductUpdate {
  return {
    name: stoynosti.name,
    slug: prazno(stoynosti.slug),
    kind: stoynosti.kind,
    categoryId: stoynosti.categoryId,
    brandId: stoynosti.brandId,
    productSeriesId: prazno(stoynosti.productSeriesId),
    shortDescription: prazno(stoynosti.shortDescription),
    description: prazno(stoynosti.description),
    metaTitle: prazno(stoynosti.metaTitle),
    metaDescription: prazno(stoynosti.metaDescription),
    manufacturerName: prazno(stoynosti.manufacturerName),
    manufacturerAddress: prazno(stoynosti.manufacturerAddress),
    euResponsibleName: prazno(stoynosti.euResponsibleName),
    euResponsibleAddress: prazno(stoynosti.euResponsibleAddress),
    safetyWarnings: prazno(stoynosti.safetyWarnings),
    engravingAllowed: stoynosti.engravingAllowed,
    engravingMaxChars: chislo(stoynosti.engravingMaxChars),
    engravingPrice: chislo(stoynosti.engravingPrice),
    engravingExtraDays: chislo(stoynosti.engravingExtraDays),
    tagIds: stoynosti.tagIds,
    pricing: null,
    inventory: null,
    shipping: null,
  };
}

/**
 * Кое поле в кой таб живее. Служи на две неща: броя грешки до името на таба и
 * скока към таба с първата грешка.
 *
 * Полетата на липсите за публикуване са вътре нарочно — сървърът връща
 * „images“, „variants“, „manufacturer“ и „euResponsible“ като имена на полета,
 * а те сочат към табове, не към полета във формата.
 */
const POLETA_PO_TAB: Record<string, string[]> = {
  osnovni: [
    'name',
    'slug',
    'kind',
    'categoryId',
    'brandId',
    'productSeriesId',
    'shortDescription',
    'tagIds',
    'sku',
    'price',
    'stock',
    'engravingMaxChars',
    'engravingPrice',
    'engravingExtraDays',
  ],
  opisanie: ['description'],
  galeriya: ['images'],
  varianti: ['variants'],
  proizvoditel: [
    'manufacturerName',
    'manufacturerAddress',
    'manufacturer',
    'euResponsibleName',
    'euResponsibleAddress',
    'euResponsible',
    'safetyWarnings',
  ],
  seo: ['metaTitle', 'metaDescription'],
};

const NAY_MNOGO = 200;

/**
 * Друг продукт е друга форма. Маршрутите с ид са без ключ за него и React пази
 * състоянието при смяната му: без ключовете тук написаното за единия продукт би
 * се сляло със записа на другия. Същото важи и от копие към копие.
 */
export function ProduktForm() {
  const { id, originalId } = useParams();

  return originalId ? (
    <FormaZaKopie key={originalId} originalId={originalId} />
  ) : (
    <Forma key={id ?? 'nov'} id={id} />
  );
}

/**
 * Чака оригинала и чак тогава рисува формата (Р180). Попълнена по-късно, с
 * ефект, тя би презаписала написаното при всяко презареждане.
 */
function FormaZaKopie({ originalId }: { originalId: string }) {
  const adres = useLocation();

  const kopie = useQuery({
    queryKey: ['produkt-za-kopie', originalId],
    queryFn: async (): Promise<Kopie> => {
      const [original, varianti] = await Promise.all([
        vzemiProdukt(originalId),
        vzemiVariantite(originalId),
      ]);

      return { original, varianti };
    },

    // Прясно при всяко отваряне и нито веднъж след него: копието е на онова,
    // което сървърът има сега, а не на запомненото отпреди половин минута.
    gcTime: 0,
    staleTime: Infinity,
  });

  if (kopie.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (kopie.isError || kopie.data.original.status === V_KOSHCHETO) {
    const nyamaGo = 'Оригиналът го няма или е в кошчето, затова няма от какво да се направи копие.';

    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {kopie.isError ? opishiGreshka(kopie.error, nyamaGo) : nyamaGo}{' '}
        <Link to={spisakOt(adres.state)} className="prod-lenta__vrazka">
          Към продуктите
        </Link>
      </p>
    );
  }

  return <Forma id={undefined} kopie={kopie.data} />;
}

function Forma({ id, kopie }: { id: string | undefined; kopie?: Kopie }) {
  const navigirai = useNavigate();
  const adres = useLocation();
  const kesh = useQueryClient();
  const { hasRole } = useAuth();

  const nov = !id;
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  // Заедно, не в две състояния: сливането чете и двете и трябва да ги види от
  // един и същ миг. `osnova` е последният приет запис. При копие тя е празната
  // форма: в базата още няма нищо и излизането трябва да пита от първия миг.
  const [{ osnova, stoynosti }, setForma] = useState(() => ({
    osnova: PRAZEN,
    stoynosti: kopie ? zaKopie(kopie) : PRAZEN,
  }));
  const [sazdaden, setSazdaden] = useState<string | null>(null);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('osnovni');

  const zapis = useQuery({
    queryKey: ['produkt', id],
    queryFn: () => vzemiProdukt(id ?? ''),
    enabled: !nov,
  });

  const darvo = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    staleTime: 5 * 60 * 1000,
  });

  const marki = useQuery({
    queryKey: ['marki', 'spisak-za-forma'],
    queryFn: () =>
      tarsiMarki({ search: '', isActive: 'true', sort: 'name', desc: false, page: 1, pageSize: NAY_MNOGO }),
    staleTime: 5 * 60 * 1000,
  });

  const tagove = useQuery({
    queryKey: ['tagove', 'spisak-za-forma'],
    queryFn: () =>
      tarsiTagove({
        search: '',
        kind: '',
        isActive: 'true',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: NAY_MNOGO,
      }),
    staleTime: 5 * 60 * 1000,
  });

  // Сериите зависят от марката: серия с едно име може да стои под две марки,
  // затова списъкът се чете след избора, не наведнъж.
  const serii = useQuery({
    queryKey: ['serii', stoynosti.brandId],
    queryFn: () => vzemiSeriite(stoynosti.brandId),
    enabled: stoynosti.brandId !== '',
  });

  /**
   * Приема запис от сървъра, без да трие написаното (Д20). След запис
   * `izprateni` са пратените стойности: спрямо тях изчистеното от сървъра не е
   * промяна, а написаното, докато заявката е пътувала, е.
   */
  function priemi(zapisat: ProductDetail, izprateni?: Stoynosti) {
    const novi = otZapisa(zapisat);

    setForma((predishna) => ({
      osnova: novi,
      stoynosti: sley(izprateni ?? predishna.osnova, predishna.stoynosti, novi),
    }));
  }

  useEffect(() => {
    if (zapis.data) {
      priemi(zapis.data);
    }
  }, [zapis.data]);

  // Новият продукт отива на своя адрес: галерията, вариантите, спецификациите
  // и съвместимостта искат ид. Тръгва от ефект, не от `onSuccess`: предпазителят
  // за незаписани промени помни последното рендиране и иначе спира и записаното
  // (Д21).
  //
  // Копието замества записа си в историята: „Назад“ иначе отваря попълнената
  // форма втори път и второ „Запази“ прави второ копие.
  const zamestva = kopie !== undefined;

  useEffect(() => {
    if (sazdaden) {
      navigirai(
        `/produkti/${sazdaden}`,
        zamestva ? { replace: true, state: adres.state } : undefined,
      );
    }
  }, [sazdaden, navigirai, zamestva, adres.state]);

  const promeneno = imaPromeni(osnova, stoynosti);

  function postavi(promyana: Partial<Stoynosti>) {
    setForma((predishna) => ({
      ...predishna,
      stoynosti: { ...predishna.stoynosti, ...promyana },
    }));

    setPoPoleta((predishni) => {
      const klyuchove = Object.keys(promyana);

      if (!klyuchove.some((klyuch) => klyuch in predishni)) {
        return predishni;
      }

      const novi = { ...predishni };

      for (const klyuch of klyuchove) {
        delete novi[klyuch];
      }

      return novi;
    });
  }

  /** Скача на таба с първата грешка: иначе червеното е зад друг таб. */
  function otidiPriGreshkite(greshki: Record<string, string>) {
    const imena = Object.keys(greshki);

    for (const [ime, poleta] of Object.entries(POLETA_PO_TAB)) {
      if (imena.some((greshka) => poleta.includes(greshka))) {
        setTab(ime);

        return;
      }
    }
  }

  /** Отказът идва по полета и от валидатора, и от проверката за пълнота (Р42). */
  function pokazhiOtkaza(greshka: unknown, zapisano = false) {
    const greshki = greshkiPoPoleta(greshka);
    const prichina = opishiGreshka(
      greshka,
      'Продуктът го няма — някой го е изтрил междувременно.',
    );

    setPoPoleta(greshki);
    otidiPriGreshkite(greshki);
    setProblem(zapisano ? `Промените са записани. ${prichina}` : prichina);
  }

  function izchistiOtkaza() {
    setProblem(null);
    setPoPoleta({});
  }

  /** Записът: един за „Запази“ и за „Публикувай“. */
  async function zapishi(izprateni: Stoynosti) {
    const telo = kamZayavka(izprateni);

    const rezultat = id
      ? await redaktirayProdukt(id, telo)
      : await sazdayProdukt({
          ...telo,
          sku: prazno(izprateni.sku),
          price: chislo(izprateni.price),
          stock: chislo(izprateni.stock),
          ...(kopie && { copyFromId: kopie.original.id }),
        });

    priemi(rezultat, izprateni);

    return rezultat;
  }

  const zapazi = useMutation({
    mutationFn: zapishi,
    onSuccess: async (rezultat) => {
      izchistiOtkaza();

      if (nov) {
        setSazdaden(rezultat.id);
      }

      await obnoviProduktite(kesh, [rezultat.id]);
    },
    onError: (greshka) => pokazhiOtkaza(greshka),
  });

  // С незаписани промени първо ги записва (Р176): иначе в магазина отива
  // старата версия, а човекът е натиснал бутона, докато гледа новата. Едно
  // действие, не две едно след друго: между тях бутоните биха се отключили.
  const publikuvay = useMutation({
    mutationFn: async (nezapisani: Stoynosti | null) => {
      let zapisano = false;

      try {
        if (nezapisani) {
          await zapishi(nezapisani);
          zapisano = true;
        }

        await publikuvayProdukt(id ?? '');
      } catch (greshka) {
        // Тук, а не в `onError`: там не се знае дали записът е минал.
        pokazhiOtkaza(greshka, zapisano);

        throw greshka;
      }
    },
    onSuccess: izchistiOtkaza,

    // И при отказ: записът може да е минал и името в таблицата да е ново.
    onSettled: () => obnoviProduktite(kesh, [id ?? '']),
  });

  const skriy = useMutation({
    mutationFn: () => skriyProdukt(id ?? ''),
    onSuccess: async () => {
      setProblem(null);

      await kesh.invalidateQueries({ queryKey: ['produkt', id] });
      await kesh.invalidateQueries({ queryKey: ['produkti'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Продуктът го няма.')),
  });

  const varni = useVrashtane({
    onSuccess: () => setProblem(null),
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Продуктът го няма.')),
  });

  // Общо за „Запази“ и за бутона на състоянието: две действия наведнъж биха
  // записали едно върху друго.
  const zaet = zapazi.isPending || publikuvay.isPending || skriy.isPending || varni.isPending;

  if (!nov && zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  // Само когато няма какво да се покаже. Неуспешно ПРЕзареждане — паднал сървър
  // след „Публикувай“ — не бива да скрие написаното и самото съобщение.
  if (!nov && zapis.isLoadingError) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(
          zapis.error,
          'Такъв продукт няма. Може да е изтрит, докато екранът е бил отворен.',
        )}
      </p>
    );
  }

  // Полетата на първия вариант важат само когато той е единственият.
  const kopiranite = kopie?.varianti.length ?? 0;

  const redoveNaDarvoto = darvo.data ? splesni(darvo.data) : [];

  const osnovni = (
    <>
      <Pole id="ime" label="Име" required error={poPoleta.name}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.name}
            maxLength={NAY_DALGO_IME}
            onChange={(event) => postavi({ name: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="slug"
        label="Адрес"
        hint="Празно значи от името, с транслитерация. Смяната на адрес записва 301 към новия."
        error={poPoleta.slug}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.slug}
            maxLength={200}
            onChange={(event) => postavi({ slug: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="vid"
        label="Тип"
        required
        hint="Типът решава кои секции се показват на продуктовата страница. Избира се веднъж, от човек, който държи предмета."
        error={poPoleta.kind}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.kind}
            onChange={(event) => postavi({ kind: event.target.value })}
          >
            {VIDOVE_PRODUKTI.map((vid) => (
              <option key={vid.kod} value={vid.kod}>
                {vid.etiket}
              </option>
            ))}
          </select>
        )}
      </Pole>

      <Pole id="kategoriya" label="Категория" required error={poPoleta.categoryId}>
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.categoryId}
            onChange={(event) => postavi({ categoryId: event.target.value })}
          >
            <option value="">—</option>
            {redoveNaDarvoto.map((red) => (
              <option key={red.vazel.id} value={red.vazel.id}>
                {' '.repeat(red.roditeli.length * 2)}
                {red.vazel.name}
              </option>
            ))}
          </select>
        )}
      </Pole>

      {/* Незаредените марки са преди грешката на полето: тя е следствие, без
          списък няма какво да се избере. */}
      <Pole
        id="marka"
        label="Марка"
        required
        error={marki.isLoadingError ? MARKITE_NE_SE_ZAREDIHA : poPoleta.brandId}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.brandId}
            onChange={(event) =>
              // Серията виси на марката: смяната на марка изпразва избора,
              // инак продуктът остава със серия от чужда марка.
              postavi({ brandId: event.target.value, productSeriesId: '' })
            }
          >
            <option value="">—</option>
            {(marki.data?.items ?? []).map((marka) => (
              <option key={marka.id} value={marka.id}>
                {marka.name}
              </option>
            ))}
          </select>
        )}
      </Pole>

      <Pole
        id="seriya"
        label="Серия"
        hint="Незадължителна. Показва се само когато марката има серии."
        error={poPoleta.productSeriesId}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.productSeriesId}
            disabled={stoynosti.brandId === '' || (serii.data ?? []).length === 0}
            onChange={(event) => postavi({ productSeriesId: event.target.value })}
          >
            <option value="">—</option>
            {(serii.data ?? []).map((seriya) => (
              <option key={seriya.id} value={seriya.id}>
                {seriya.name}
              </option>
            ))}
          </select>
        )}
      </Pole>

      <Pole
        id="kratko"
        label="Кратко описание"
        hint="Двата-три реда до цената. Иска се при публикуване."
        error={poPoleta.shortDescription}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.shortDescription}
            maxLength={600}
            onChange={(event) => postavi({ shortDescription: event.target.value })}
          />
        )}
      </Pole>

      <fieldset className="prod-fieldset">
        <legend className="forma__etiket">Тагове</legend>

        {/* „Няма активни тагове.“ е отговор на сървъра. Докато го няма, екранът
            не знае дали има тагове, и не го твърди (Д14). */}
        {tagove.isLoadingError ? (
          <p className="forma__greshka">Таговете не се заредиха. Опресни страницата.</p>
        ) : tagove.data?.items.length === 0 ? (
          <p className="prod-prazno">Няма активни тагове.</p>
        ) : (
          <div className="prod-otmetki">
            {(tagove.data?.items ?? []).map((tag) => (
              <label className="prod-otmetka" key={tag.id}>
                <input
                  type="checkbox"
                  checked={stoynosti.tagIds.includes(tag.id)}
                  onChange={(event) =>
                    postavi({
                      tagIds: event.target.checked
                        ? [...stoynosti.tagIds, tag.id]
                        : stoynosti.tagIds.filter((edin) => edin !== tag.id),
                    })
                  }
                />
                {tag.name}
              </label>
            ))}
          </div>
        )}
      </fieldset>

      {kopiranite > 1 && (
        <fieldset className="prod-fieldset">
          <legend className="forma__etiket">Варианти</legend>

          <p className="forma__podskazka">
            Копират се {kopiranite} варианта с цените и наличностите им.
            Артикулните номера се попълват след записа, в „Варианти“.
          </p>
        </fieldset>
      )}

      {nov && kopiranite <= 1 && (
        <fieldset className="prod-fieldset">
          <legend className="forma__etiket">Първият вариант</legend>

          <p className="forma__podskazka">
            Всеки продукт има поне един вариант: цената, артикулният номер и
            наличността са негови, не на продукта. Продукт с оси получава
            матрицата си след първия запис.
          </p>

          <div className="prod-reshetka">
            <Pole id="sku" label="Артикулен номер" error={poPoleta.sku}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="text"
                  value={stoynosti.sku}
                  maxLength={64}
                  onChange={(event) => postavi({ sku: event.target.value })}
                />
              )}
            </Pole>

            <Pole id="cena" label="Цена, €" error={poPoleta.price}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="number"
                  min={0}
                  step="0.01"
                  value={stoynosti.price}
                  onChange={(event) => postavi({ price: event.target.value })}
                />
              )}
            </Pole>

            <Pole id="nalichnost" label="Наличност" error={poPoleta.stock}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="number"
                  min={0}
                  step="1"
                  value={stoynosti.stock}
                  onChange={(event) => postavi({ stock: event.target.value })}
                />
              )}
            </Pole>
          </div>
        </fieldset>
      )}

      <fieldset className="prod-fieldset">
        <legend className="forma__etiket">Гравиране</legend>

        <label className="prod-otmetka">
          <input
            type="checkbox"
            checked={stoynosti.engravingAllowed}
            onChange={(event) => postavi({ engravingAllowed: event.target.checked })}
          />
          приема гравиране
        </label>

        <p className="forma__podskazka">
          Гравираната стока е персонализирана: правото на отказ не важи за нея и
          страницата го казва при самата опция, не след плащането.
        </p>

        {stoynosti.engravingAllowed && (
          <div className="prod-reshetka">
            <Pole id="gravirane-znaci" label="Най-много знаци" error={poPoleta.engravingMaxChars}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="number"
                  min={1}
                  step="1"
                  value={stoynosti.engravingMaxChars}
                  onChange={(event) => postavi({ engravingMaxChars: event.target.value })}
                />
              )}
            </Pole>

            <Pole id="gravirane-cena" label="Цена, €" error={poPoleta.engravingPrice}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="number"
                  min={0}
                  step="0.01"
                  value={stoynosti.engravingPrice}
                  onChange={(event) => postavi({ engravingPrice: event.target.value })}
                />
              )}
            </Pole>

            <Pole id="gravirane-dni" label="Допълнителни дни" error={poPoleta.engravingExtraDays}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="number"
                  min={0}
                  step="1"
                  value={stoynosti.engravingExtraDays}
                  onChange={(event) => postavi({ engravingExtraDays: event.target.value })}
                />
              )}
            </Pole>
          </div>
        )}
      </fieldset>
    </>
  );

  const opisanie = (
    <Pole
      id="opisanie"
      label="Пълно описание"
      hint={PODSKAZKA_ZA_HTML}
      error={poPoleta.description}
    >
      {(rekviziti) => (
        <RedaktorNaTekst
          id={rekviziti.id}
          aria-invalid={rekviziti['aria-invalid']}
          aria-describedby={rekviziti['aria-describedby']}
          value={stoynosti.description}
          onChange={(stoynost) => postavi({ description: stoynost })}
        />
      )}
    </Pole>
  );

  const proizvoditel = (
    <>
      <p className="forma__podskazka">
        Чл. 19 от Регламент (ЕС) 2023/988 иска данните на производителя и на
        отговорното лице в ЕС да се виждат в основното продуктово съдържание.
        Затова са полета при въвеждането и условие за публикуване, не проверка
        след него.
      </p>

      <Pole id="proizvoditel-ime" label="Производител" error={poPoleta.manufacturerName}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.manufacturerName}
            maxLength={200}
            onChange={(event) => postavi({ manufacturerName: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="proizvoditel-adres"
        label="Адрес на производителя"
        error={poPoleta.manufacturerAddress}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.manufacturerAddress}
            maxLength={300}
            onChange={(event) => postavi({ manufacturerAddress: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="otgovorno-ime"
        label="Отговорно лице в ЕС"
        hint="Иска се винаги. Когато производителят е в ЕС, впиши него."
        error={poPoleta.euResponsibleName}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.euResponsibleName}
            maxLength={200}
            onChange={(event) => postavi({ euResponsibleName: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="otgovorno-adres"
        label="Адрес на отговорното лице"
        error={poPoleta.euResponsibleAddress}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.euResponsibleAddress}
            maxLength={300}
            onChange={(event) => postavi({ euResponsibleAddress: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="preduprezhdeniya"
        label="Предупреждения за безопасност"
        hint="Ако предметът има такива: малки части, мастило, батерия."
        error={poPoleta.safetyWarnings}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.safetyWarnings}
            maxLength={1000}
            onChange={(event) => postavi({ safetyWarnings: event.target.value })}
          />
        )}
      </Pole>
    </>
  );

  const seo = (
    <>
      <Pole
        id="meta-zaglavie"
        label="SEO заглавие"
        hint="Празно значи името на продукта. До 200 знака; търсачката показва около 60."
        error={poPoleta.metaTitle}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.metaTitle}
            maxLength={200}
            onChange={(event) => postavi({ metaTitle: event.target.value })}
          />
        )}
      </Pole>

      <Pole
        id="meta-opisanie"
        label="SEO описание"
        hint="До 400 знака. Търсачката показва първите около 160."
        error={poPoleta.metaDescription}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.metaDescription}
            maxLength={400}
            onChange={(event) => postavi({ metaDescription: event.target.value })}
          />
        )}
      </Pole>

      <p className="forma__podskazka">
        Адресът на витрината ще е <code>/produkt/{stoynosti.slug || '…'}</code>
        {imaStranicaVMagazina(zapis.data?.status ?? '') && stoynosti.slug !== '' && (
          <>
            {' · '}
            {/* Етап 7: човекът вижда страницата си, и черновата, преди да я
                публикува. За свален продукт връзката я няма: няма и страница
                (Д26). */}
            <a href={kamProdukt(stoynosti.slug)} target="_blank" rel="noreferrer">
              Виж в магазина
            </a>
          </>
        )}
      </p>
    </>
  );

  function greshkiVTab(ime: string): number {
    return (POLETA_PO_TAB[ime] ?? []).filter((pole) => pole in poPoleta).length;
  }

  const tabove: FormTab[] = [
    { id: 'osnovni', label: 'Основни', errors: greshkiVTab('osnovni'), content: osnovni },
    { id: 'opisanie', label: 'Описание', errors: greshkiVTab('opisanie'), content: opisanie },
  ];

  if (!nov && id) {
    tabove.push(
      {
        id: 'galeriya',
        label: 'Галерия',
        errors: greshkiVTab('galeriya'),
        content: <ProduktGaleriya produktId={id} mozheDaPishe={mozheDaPishe} />,
      },
      {
        id: 'varianti',
        label: 'Варианти',
        errors: greshkiVTab('varianti'),
        content: <ProduktVarianti produktId={id} mozheDaPishe={mozheDaPishe} />,
      },
      {
        id: 'specifikacii',
        label: 'Спецификации',
        content: <ProduktSpecifikacii produktId={id} mozheDaPishe={mozheDaPishe} />,
      },
      {
        id: 'savmestimost',
        label: 'Съвместимост',
        content: <ProduktSavmestimost produktId={id} mozheDaPishe={mozheDaPishe} />,
      },
    );
  }

  tabove.push(
    {
      id: 'proizvoditel',
      label: 'Производител',
      errors: greshkiVTab('proizvoditel'),
      content: proizvoditel,
    },
    { id: 'seo', label: 'SEO', errors: greshkiVTab('seo'), content: seo },
  );

  const lipsi = zapis.data?.publishGaps ?? [];

  return (
    <>
      {!nov && zapis.data && (
        <LentaNaSastoyanieto
          produkt={zapis.data}
          mozheDaPishe={mozheDaPishe}
          zaet={zaet}
          onPublikuvay={() => publikuvay.mutate(promeneno ? stoynosti : null)}
          onSkriy={() => skriy.mutate()}
          onVarni={() => varni.mutate(zapis.data.id)}
          onKamTab={(ime) => setTab(ime)}
          lipsi={lipsi}
        />
      )}

      {/* Над табовете, не в някой от тях: отказът идва и при отворена „Галерия“
          (Д22). */}
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      {/* Новият продукт се отваря наново на своя адрес, затова написаното,
          докато заявката пътува, няма къде да остане. По-добре да не се пише,
          отколкото да се изгуби. */}
      <div inert={nov && zaet}>
        <FormPage
          title={nov ? 'Нов продукт' : (zapis.data?.name ?? 'Продукт')}
          description={
            kopie
              ? `Копие на „${kopie.original.name}“. Снимките, вариантите, спецификациите и съвместимостта се копират, когато натиснеш „Запази“.`
              : nov
                ? 'Продуктът се създава като чернова. Галерията, вариантите и спецификациите идват след първия запис.'
                : undefined
          }
          tabs={tabove}
          activeTab={tab}
          onTabChange={setTab}
          dirty={promeneno}
          saving={zaet}
          onSave={() => zapazi.mutate(stoynosti)}
          onCancel={() => navigirai(spisakOt(adres.state))}
        />
      </div>
    </>
  );
}

interface LentaProps {
  produkt: ProductDetail;
  mozheDaPishe: boolean;
  zaet: boolean;
  lipsi: { field: string; message: string }[];
  onPublikuvay: () => void;
  onSkriy: () => void;
  onVarni: () => void;
  onKamTab: (ime: string) => void;
}

/** Табът, в който се оправя дадена липса. */
const TAB_PO_LIPSA: Record<string, string> = {
  categoryId: 'osnovni',
  brandId: 'osnovni',
  shortDescription: 'osnovni',
  description: 'opisanie',
  images: 'galeriya',
  variants: 'varianti',
  manufacturer: 'proizvoditel',
  euResponsible: 'proizvoditel',
};

/**
 * Лентата горе: състоянието и какво остава до публикуването.
 *
 * Липсите се изброяват НА МЯСТО, с връзка към таба, в който се оправят.
 * Проучването е категорично: „Продукт с непопълнени данни за производителя или
 * без цена в двете валути не се публикува. Това е по-надеждно от проверка след
 * публикуване, защото каталогът е голям и расте.“
 */
function LentaNaSastoyanieto({
  produkt,
  mozheDaPishe,
  zaet,
  lipsi,
  onPublikuvay,
  onSkriy,
  onVarni,
  onKamTab,
}: LentaProps) {
  const publikuvan = produkt.status === 'Published';
  const vKoshcheto = produkt.status === V_KOSHCHETO;

  return (
    <section className="prod-lenta">
      <div className="prod-lenta__gore">
        <span className={`prod-sastoyanie prod-sastoyanie--${produkt.status.toLowerCase()}`}>
          {imeNaSastoyanie(produkt.status)}
        </span>

        {produkt.publishedAt && (
          <span className="prod-lenta__data">
            публикуван на{' '}
            {new Intl.DateTimeFormat('bg-BG', { dateStyle: 'medium' }).format(
              new Date(produkt.publishedAt),
            )}
          </span>
        )}

        {mozheDaPishe && (
          <span className="prod-lenta__butoni">
            {vKoshcheto ? (
              <button type="button" className="forma__but" disabled={zaet} onClick={onVarni}>
                Върни
              </button>
            ) : publikuvan ? (
              <button type="button" className="forma__but" disabled={zaet} onClick={onSkriy}>
                Скрий
              </button>
            ) : (
              <button
                type="button"
                className="forma__but forma__but--glaven"
                disabled={zaet}
                onClick={onPublikuvay}
              >
                {zaet ? 'Изчакай…' : 'Публикувай'}
              </button>
            )}
          </span>
        )}
      </div>

      {/* В кошчето липсите не са работа за вършене: първо се решава дали
          продуктът се връща. */}
      {lipsi.length > 0 && !vKoshcheto && (
        <div className="prod-lenta__lipsi">
          <p>
            До публикуване остават {lipsi.length}{' '}
            {lipsi.length === 1 ? 'нещо' : 'неща'}:
          </p>

          <ul>
            {lipsi.map((lipsa) => {
              const kadeSeOpravya = TAB_PO_LIPSA[lipsa.field];

              return (
                <li key={lipsa.field}>
                  {kadeSeOpravya ? (
                    <button
                      type="button"
                      className="prod-lenta__vrazka"
                      onClick={() => onKamTab(kadeSeOpravya)}
                    >
                      {lipsa.message}
                    </button>
                  ) : (
                    lipsa.message
                  )}
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </section>
  );
}
