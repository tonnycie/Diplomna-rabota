import { useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { redaktirayProdukt, vzemiProdukt } from '../api/produkti';
import type { ProductDetail, ProductUpdate } from '../api/produkti';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { PazachNaPromenite } from '../components/PazachNaPromenite';
import { VizualenRedaktor } from '../components/VizualenRedaktor';
import { obnoviProduktite } from '../hooks/useVrashtane';
import { imaPromeni, sley } from '../slivaneNaForma';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';
import { ProduktDanni } from './ProduktDanni';
import { ProduktRedaktiraneLenta } from './ProduktRedaktiraneLenta';
import { ProduktSekciya } from './ProduktSekciya';
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './ProduktRedaktirane.css';

/** Полетата, които страницата вече променя. Всяко друго се връща непроменено (Р199). */
interface Stoynosti {
  name: string;
  description: string;
  shortDescription: string;
}

function otZapisa(produkt: ProductDetail | null): Stoynosti {
  return {
    name: produkt?.name ?? '',
    description: produkt?.description ?? '',
    shortDescription: produkt?.shortDescription ?? '',
  };
}

/**
 * Записът презаписва целия продукт: пропуснато поле се изчиства. Затова всичко, което
 * страницата още не показва, се връща, каквото е дошло. Списъкът е изписан, за да спре
 * билдът, ако `ProductUpdate` получи ново поле.
 */
function kamZayavka(
  produkt: ProductDetail,
  { name, description, shortDescription }: Stoynosti,
): ProductUpdate {
  return {
    name,
    slug: produkt.slug,
    kind: produkt.kind,
    categoryId: produkt.categoryId,
    brandId: produkt.brandId,
    productSeriesId: produkt.productSeriesId,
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
    engravingMaxChars: produkt.engravingMaxChars,
    engravingPrice: produkt.engravingPrice,
    engravingExtraDays: produkt.engravingExtraDays,
    tagIds: produkt.tagIds,
    sortOrder: produkt.sortOrder,
  };
}

interface ProduktRedaktiraneProps {
  /** Нов продукт, и при дублиране: още няма какво да се чете и къде да се запише. */
  isNew?: boolean;
}

/**
 * „Редактиране на продукт“. Работят заглавието, постоянната връзка и двете описания;
 * другите секции са само вид (Р194) и проработват една по една, всяка със своя
 * задача, от старата форма в `ProduktForm.tsx`.
 */
export function ProduktRedaktirane({ isNew = false }: ProduktRedaktiraneProps) {
  const { id, originalId } = useParams();

  // Друг продукт е друга форма: без ключовете написаното за единия би се сляло със
  // записа на другия.
  return isNew || !id ? (
    <Stranica key={originalId ?? 'nov'} produkt={null} />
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

  return <Stranica produkt={zapis.data} />;
}

function Stranica({ produkt }: { produkt: ProductDetail | null }) {
  const kesh = useQueryClient();
  const { hasRole } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  // Заедно, не в две състояния: сливането чете и двете и трябва да ги види от един и
  // същ миг. `osnova` е последният приет запис.
  const [{ osnova, stoynosti }, setForma] = useState(() => {
    const procheteno = otZapisa(produkt);

    return { osnova: procheteno, stoynosti: procheteno };
  });
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  // `isPending` идва с едно рисуване по-късно и двоен клик го изпреварва.
  const patuva = useRef(false);

  /**
   * Приема запис от сървъра, без да трие написаното (Д20). След запис `izprateni` са
   * пратените стойности: спрямо тях изчистеното от сървъра не е промяна, а написаното,
   * докато заявката е пътувала, е.
   */
  function priemi(zapisat: ProductDetail, izprateni?: Stoynosti) {
    const novi = otZapisa(zapisat);

    setForma((predishna) => ({
      osnova: novi,
      stoynosti: sley(izprateni ?? predishna.osnova, predishna.stoynosti, novi),
    }));
  }

  useEffect(() => {
    if (produkt) {
      priemi(produkt);
    }
  }, [produkt]);

  const promeneno = imaPromeni(osnova, stoynosti);

  function postavi(promyana: Partial<Stoynosti>) {
    setForma((predishna) => ({
      ...predishna,
      stoynosti: { ...predishna.stoynosti, ...promyana },
    }));

    setPoPoleta((predishni) =>
      Object.fromEntries(Object.entries(predishni).filter(([pole]) => !(pole in promyana))));
  }

  function pokazhiOtkaza(greshka: unknown) {
    const greshki = greshkiPoPoleta(greshka);

    // Поле, което страницата още няма, се казва тук: иначе отказът не сочи нищо.
    const drugi = Object.entries(greshki)
      .filter(([pole]) => !(pole in stoynosti))
      .map(([, prichina]) => prichina);

    setPoPoleta(greshki);
    setProblem(
      [
        opishiGreshka(greshka, 'Продуктът го няма — някой го е изтрил междувременно.'),
        ...drugi,
      ].join(' '),
    );
  }

  const obnovi = useMutation({
    mutationFn: ({ zapis, izprateni }: { zapis: ProductDetail; izprateni: Stoynosti }) =>
      redaktirayProdukt(zapis.id, kamZayavka(zapis, izprateni)),

    // Без мрежа иначе заявката чака мълчаливо и бутонът стои на „Записва…“.
    networkMode: 'always',
    onSuccess: async (rezultat, { izprateni }) => {
      setPoPoleta({});
      priemi(rezultat, izprateni);

      await obnoviProduktite(kesh, [rezultat.id]);
    },
    onError: pokazhiOtkaza,
    onSettled: () => {
      patuva.current = false;
    },
  });

  function zapishi(zapis: ProductDetail) {
    if (patuva.current) {
      return;
    }

    patuva.current = true;
    setProblem(null);
    obnovi.mutate({ zapis, izprateni: stoynosti });
  }

  return (
    <div className="prod-strana">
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
            <div className="prod-strana__telo">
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
            <div className="prod-strana__telo">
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

          <ProduktDanni />
        </div>

        <ProduktRedaktiraneLenta
          update={
            mozheDaPishe && (
              <button
                type="button"
                className="forma__but forma__but--glaven"
                disabled={!produkt || !promeneno || obnovi.isPending}
                onClick={() => produkt && zapishi(produkt)}
              >
                {obnovi.isPending ? 'Записва…' : 'Обновяване'}
              </button>
            )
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

              {!produkt && (
                <p className="prod-strana__podskazka">
                  Нов продукт ще може да се запише, когато проработят категориите и марките.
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
