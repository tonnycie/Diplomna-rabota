import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaVIzrechenie } from '../api/audit';
import { zashtoNeSePokazva } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  bezRazshirenie,
  eDokument,
  iztriyFayl,
  razmerVKb,
  redaktirayFayl,
  tipNaFayla,
  vzemiFayl,
} from '../api/media';
import type { MediaChange, MediaDetail } from '../api/media';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { useKachvane } from '../components/KachvaneProvider';
import { KopiraneNaVrazkata } from '../components/KopiraneNaVrazkata';
import { PazachNaPromenite } from '../components/PazachNaPromenite';
import { PoleSTagove } from '../components/PoleSTagove';
import { Vapros } from '../components/Vapros';
import { imaPromeni, sley } from '../slivaneNaForma';
import type { Tag } from '../tagoveVTekst';
import { kamFayl } from '../vitrina';
import '../components/templates/FormPage.css';
import './MediyaDetail.css';

const NYAMA_GO = 'Такъв файл няма. Може да е изтрит, докато страницата е била отворена.';

/** Под това Merchant Center на Google не приема снимка на продукт от 31.01.2027. */
const NAY_MALKO_ZA_GOOGLE = 500;

/** „Редактиране на информация за файл“ (Р188). */
export function MediyaDetail() {
  const { id = '' } = useParams();

  const { data, error } = useQuery({
    queryKey: ['mediya-fayl', id],
    queryFn: () => vzemiFayl(id),
  });

  // Пита се за данните, не за грешката: след запис файлът се чете наново и
  // паднала връзка тогава би заместила формата заедно с написаното в нея.
  if (!data) {
    return error ? (
      <p role="alert" style={{ color: 'var(--error)' }}>
        {opishiGreshka(error, NYAMA_GO)}
      </p>
    ) : (
      <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>
    );
  }

  // Ключ по ид: при друг файл формата започва отначало, вместо да задържи
  // написаното за предишния.
  return <Redaktirane key={data.id} id={id} fayl={data} />;
}

interface Stoynosti {
  title: string;
  altText: string;
  shortDescription: string;
  longDescription: string;
}

/**
 * Файл без заглавие показва името си. В базата заглавието остава празно (Р188):
 * иначе „IMG_4821“ би изглеждало като написано от човек.
 */
function otZapisa(fayl: MediaDetail): Stoynosti {
  return {
    title: fayl.title ?? bezRazshirenie(fayl.originalFileName),
    altText: fayl.altText ?? '',
    shortDescription: fayl.shortDescription ?? '',
    longDescription: fayl.longDescription ?? '',
  };
}

function kamZayavka(fayl: MediaDetail, stoynosti: Stoynosti): MediaChange {
  const zaglavie = stoynosti.title.trim();

  return {
    title: zaglavie === bezRazshirenie(fayl.originalFileName).trim() ? null : zaglavie || null,
    altText: stoynosti.altText.trim() || null,
    shortDescription: stoynosti.shortDescription.trim() || null,
    longDescription: stoynosti.longDescription.trim() || null,
  };
}

interface Saobshtenie {
  vid: 'uspeh' | 'otkaz';
  tekst: string;
}

function Redaktirane({ id, fayl }: { id: string; fayl: MediaDetail }) {
  const kesh = useQueryClient();
  const navigirai = useNavigate();
  const { hasRole } = useAuth();
  const { mahniFayl } = useKachvane();

  // Изтриването иска политика „каталог“, а библиотеката е за всеки служител.
  // Бутон, който винаги връща 403, е по-лош от липсващ.
  const mozheDaIztriva = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  // Заедно, не в две състояния: сливането чете и двете и трябва да ги види от
  // един и същ миг. `osnova` е последният приет запис.
  const [{ osnova, stoynosti }, setForma] = useState(() => {
    const nachalni = otZapisa(fayl);

    return { osnova: nachalni, stoynosti: nachalni };
  });
  const [otvoreni, setOtvoreni] = useState<readonly Tag[]>([]);
  const [greshki, setGreshki] = useState<Record<string, string>>({});
  const [saobshtenie, setSaobshtenie] = useState<Saobshtenie | null>(null);
  const [pitaZaIztrivane, setPitaZaIztrivane] = useState(false);
  const [iztrit, setIztrit] = useState(false);
  const [lipsva, setLipsva] = useState(false);

  /**
   * Приема запис от сървъра, без да трие написаното. След запис `izprateni` са
   * пратените стойности: спрямо тях почистеното от сървъра не е промяна, а
   * написаното, докато заявката е пътувала, е.
   */
  function priemi(zapisan: MediaDetail, izprateni?: Stoynosti) {
    const novi = otZapisa(zapisan);

    setForma((predishna) => ({
      osnova: novi,
      stoynosti: sley(izprateni ?? predishna.osnova, predishna.stoynosti, novi),
    }));
  }

  useEffect(() => {
    priemi(fayl);
  }, [fayl]);

  function postavi(pole: keyof Stoynosti, stoynost: string) {
    setForma((predishna) => ({
      ...predishna,
      stoynosti: { ...predishna.stoynosti, [pole]: stoynost },
    }));

    // Отказът остава, докато човекът не опита пак: той казва какво да оправи.
    setSaobshtenie((predishno) => (predishno?.vid === 'uspeh' ? null : predishno));

    setGreshki(({ [pole]: _, ...ostanali }) => ostanali);
  }

  const zapis = useMutation({
    mutationFn: (izprateni: Stoynosti) => redaktirayFayl(id, kamZayavka(fayl, izprateni)),
    onSuccess: (zapisan, izprateni) => {
      priemi(zapisan, izprateni);
      setSaobshtenie({ vid: 'uspeh', tekst: 'Промените са записани.' });

      // Незатворените ги е затворил сървърът.
      setOtvoreni([]);

      // Текстовете се виждат и в „Библиотека“, и в избора на снимка, и в
      // галерията на продукта, а всяко от тях е отделен кеш. Не се чакат:
      // записът вече е станал.
      for (const klyuch of [
        ['mediya-fayl', id],
        ['mediya'],
        ['mediya-izbor'],
        ['produkt-galeriya'],
      ]) {
        void kesh.invalidateQueries({ queryKey: klyuch });
      }
    },
    onError: (problem: unknown) => {
      setGreshki(greshkiPoPoleta(problem));
      setSaobshtenie({ vid: 'otkaz', tekst: opishiGreshka(problem, NYAMA_GO) });
    },
  });

  const iztrivane = useMutation({
    mutationFn: () => iztriyFayl(id),
    onSuccess: () => {
      // Ид-то е от записа, не от адреса: сървърът приема и друг запис на
      // същото ид, а списъкът с качените пази неговия.
      mahniFayl(fayl.id);

      // Махат се, вместо само да остареят: старото съдържание се показва, докато
      // новото пътува, и изтритата снимка още би могла да се избере (Д37).
      // `mediya-fayl` не се пипа, защото страницата му още е отворена.
      kesh.removeQueries({ queryKey: ['mediya'] });
      kesh.removeQueries({ queryKey: ['mediya-izbor'] });

      setIztrit(true);
    },
    onError: (problem: unknown) => {
      setPitaZaIztrivane(false);
      setSaobshtenie({ vid: 'otkaz', tekst: opishiGreshka(problem, NYAMA_GO) });
    },
  });

  // От ефект, не от `onSuccess`: пазачът помни последното рендиране и иначе
  // пита за незаписани промени във файл, който вече го няма (Д21). `replace`,
  // за да не води „Назад“ към 404.
  useEffect(() => {
    if (iztrit) {
      navigirai('/mediya', { replace: true });
    }
  }, [iztrit, navigirai]);

  function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSaobshtenie(null);
    setGreshki({});
    zapis.mutate(stoynosti);
  }

  const dokument = eDokument(fayl);
  const adres = kamFayl(fayl.url);

  return (
    <div className="mediya-detayl">
      <header className="mediya-detayl__glava">
        <h1 className="mediya-detayl__zaglavie">Редактиране на информация за файл</h1>

        <Link className="mediya-detayl__dobavyane" to="/mediya/dobavi">
          Добавяне на файл
        </Link>
      </header>

      <form className="mediya-detayl__koloni" onSubmit={onSubmit}>
        <div className="mediya-detayl__sadarzhanie">
          <div className="mediya-detayl__ime">
            <label className="sr" htmlFor="title">
              Заглавие
            </label>
            <input
              id="title"
              className="forma__vhod mediya-detayl__ime-pole"
              value={stoynosti.title}
              maxLength={256}
              {...opisanieNaGreshka('title', greshki)}
              onChange={(event) => postavi('title', event.target.value)}
            />
            <Greshka pole="title" greshki={greshki} />

            <p className="mediya-detayl__vrazka">
              Постоянна връзка:{' '}
              <a href={adres} target="_blank" rel="noreferrer">
                {adres}
              </a>
            </p>
          </div>

          {dokument ? (
            <div className="mediya-detayl__ramka">
              <span className="mediya-detayl__dokument" aria-hidden="true">
                {tipNaFayla(fayl.contentType)}
              </span>

              <a className="mediya-detayl__otvori" href={fayl.url} target="_blank" rel="noreferrer">
                Отвори документа
              </a>
            </div>
          ) : (
            <Snimka fayl={fayl} mozheDaIztriva={mozheDaIztriva} onLipsva={setLipsva} />
          )}

          {/* Документът няма алтернативен текст: екранният четец чете самия PDF. */}
          {!dokument && (
            <div className="forma__pole mediya-detayl__alt">
              <label className="forma__etiket" htmlFor="altText">
                Алтернативен текст
              </label>
              <textarea
                id="altText"
                className="forma__vhod mediya-detayl__dva-reda"
                rows={2}
                value={stoynosti.altText}
                maxLength={512}
                placeholder="Какво се вижда на снимката"
                {...opisanieNaGreshka('altText', greshki)}
                onChange={(event) => postavi('altText', event.target.value)}
              />
              <Greshka pole="altText" greshki={greshki} />
            </div>
          )}

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="shortDescription">
              Надпис под снимката
            </label>
            <textarea
              id="shortDescription"
              className="forma__vhod mediya-detayl__dva-reda"
              rows={2}
              value={stoynosti.shortDescription}
              maxLength={512}
              {...opisanieNaGreshka('shortDescription', greshki)}
              onChange={(event) => postavi('shortDescription', event.target.value)}
            />
            <Greshka pole="shortDescription" greshki={greshki} />
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="longDescription">
              Описание
            </label>
            <PoleSTagove
              id="longDescription"
              value={stoynosti.longDescription}
              maxLength={8000}
              otvoreni={otvoreni}
              onOtvoreni={setOtvoreni}
              {...opisanieNaGreshka('longDescription', greshki)}
              onChange={(stoynost) => postavi('longDescription', stoynost)}
            />
            <Greshka pole="longDescription" greshki={greshki} />
          </div>
        </div>

        <section className="mediya-detayl__karta" aria-labelledby="zapazvane">
          <h2 id="zapazvane" className="mediya-detayl__karta-zaglavie">
            Запазване
          </h2>

          <div className="mediya-detayl__danni">
            <p className="mediya-detayl__s-ikona">
              <Ikona pat="M7 3v3M17 3v3M4 9.5h16M5.5 5h13A1.5 1.5 0 0 1 20 6.5v12a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 18.5v-12A1.5 1.5 0 0 1 5.5 5z" />
              <span>
                Качен на: <strong>{kogaVIzrechenie(fayl.createdAt)}</strong>
              </span>
            </p>

            <p className="mediya-detayl__s-ikona">
              <Ikona pat="M15.5 8a3.5 3.5 0 1 1-7 0 3.5 3.5 0 0 1 7 0zM5 20c0-3.6 3-6 7-6s7 2.4 7 6" />
              <span>
                Качено от <KoyEKachil fayl={fayl} />
              </span>
            </p>

            <AdresNaFayla adres={adres} />

            {!lipsva && (
              <p>
                {/* С `download`: без него браузърът смята връзката за напускане,
                    пита за незаписаните промени и не сваля нищо. */}
                <a className="mediya-detayl__svalyane" href={fayl.downloadUrl} download>
                  Сваляне на файл
                </a>
              </p>
            )}

            <p>
              Име на файл: <strong>{fayl.originalFileName}</strong>
            </p>
            <p>
              Тип на файла: <strong>{tipNaFayla(fayl.contentType)}</strong>
            </p>
            <p>
              Размер на файла: <strong>{razmerVKb(fayl.sizeBytes)}</strong>
            </p>

            {!dokument && (
              <p>
                Размери:{' '}
                <strong>
                  {fayl.width} на {fayl.height} пиксела
                </strong>
              </p>
            )}

            {!dokument && Math.min(fayl.width, fayl.height) < NAY_MALKO_ZA_GOOGLE && (
              <p className="mediya-detayl__preduprezhdenie">
                Под 500×500. От 31.01.2027 Google не приема толкова малки снимки за продукти.
              </p>
            )}
          </div>

          <div className="mediya-detayl__deystviya">
            {/* Елементът е тук и без съобщение: екранният четец чете промяната в
                него, а не появата му. */}
            <div role="status">
              {saobshtenie?.vid === 'uspeh' && (
                <p className="mediya-detayl__uspeh">{saobshtenie.tekst}</p>
              )}
            </div>

            {saobshtenie?.vid === 'otkaz' && (
              <p className="mediya-detayl__otkaz" role="alert">
                {saobshtenie.tekst}
              </p>
            )}

            <div className="mediya-detayl__butoni">
              {mozheDaIztriva && (
                <button
                  type="button"
                  className="mediya-detayl__iztriy"
                  onClick={() => {
                    setSaobshtenie(null);
                    setPitaZaIztrivane(true);
                  }}
                >
                  Изтриване завинаги
                </button>
              )}

              <button
                type="submit"
                className="forma__but forma__but--glaven mediya-detayl__obnovi"
                disabled={zapis.isPending}
              >
                {zapis.isPending ? 'Записване…' : 'Обновяване'}
              </button>
            </div>
          </div>
        </section>
      </form>

      {pitaZaIztrivane && (
        <Vapros
          title="Изтриване завинаги"
          text={`„${fayl.title ?? fayl.originalFileName}“ ще изчезне от библиотеката и от диска. Това не може да се върне.`}
          confirmLabel="Изтрий завинаги"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate()}
          onClose={() => setPitaZaIztrivane(false)}
        />
      )}

      <PazachNaPromenite dirty={!iztrit && imaPromeni(osnova, stoynosti)} />
    </div>
  );
}

/** Името води към профила само за администратор: за другите маршрутът е затворен. */
function KoyEKachil({ fayl }: { fayl: MediaDetail }) {
  const { hasRole } = useAuth();

  if (!fayl.uploadedByName) {
    return <strong>изтрит потребител</strong>;
  }

  if (!hasRole(ROLES.administrator)) {
    return <strong>{fayl.uploadedByName}</strong>;
  }

  return (
    <Link className="mediya-detayl__chovek" to={`/potrebiteli/${fayl.uploadedByUserId}`}>
      {fayl.uploadedByName}
    </Link>
  );
}

function AdresNaFayla({ adres }: { adres: string }) {
  const pole = useRef<HTMLInputElement>(null);

  // Кой пореден отказ на клипборда е: и при втори адресът се маркира отново.
  const [otkazi, setOtkazi] = useState(0);

  // Фокусът отива в полето: само така маркираният текст се копира с Ctrl+C.
  useEffect(() => {
    if (otkazi > 0) {
      pole.current?.focus();
      pole.current?.select();
    }
  }, [otkazi]);

  return (
    <div className="mediya-detayl__adres">
      <label className="forma__etiket" htmlFor="adres-na-fayla">
        Адрес на файла:
      </label>
      <input
        ref={pole}
        id="adres-na-fayla"
        className="forma__vhod mediya-detayl__adres-pole"
        readOnly
        value={adres}
        aria-describedby={otkazi > 0 ? 'adres-otkaz' : undefined}
      />

      {otkazi > 0 && (
        <p id="adres-otkaz" className="mediya-detayl__adres-otkaz">
          Копирането не стана. Копирай връзката оттук.
        </p>
      )}

      <KopiraneNaVrazkata
        adres={adres}
        nadpis="Копиране на връзката в клипборда"
        etiket="Копиране на връзката в клипборда"
        saobshtenie="Връзката към файла е копирана."
        onUspeh={() => setOtkazi(0)}
        onOtkaz={() => setOtkazi((predi) => predi + 1)}
      />
    </div>
  );
}

interface SnimkaProps {
  fayl: MediaDetail;
  mozheDaIztriva: boolean;

  /** Дали и оригиналът липсва: тогава няма и какво да се свали. */
  onLipsva: (lipsva: boolean) => void;
}

/**
 * Снимката, а ако не се покаже, причината. Останалата страница работи и тогава:
 * текстовете са в базата, не във файла.
 */
function Snimka({ fayl, mozheDaIztriva, onLipsva }: SnimkaProps) {
  const ramka = useRef<HTMLDivElement>(null);

  // „gallery“, а не оригиналът: той може да е 10 000 пиксела широк и браузърът
  // ще го свие, но ще изтегли всичките му мегабайти.
  const galeriya = fayl.renditions.find((versiya) => versiya.variant === 'gallery');

  const [sOriginala, setSOriginala] = useState(false);
  const [padna, setPadna] = useState(false);
  const [prichina, setPrichina] = useState<string | null>(null);

  useEffect(() => {
    if (!padna) {
      return;
    }

    // Екранът може да е сменен, преди отговорът да дойде, а в разработка
    // `StrictMode` пуска ефекта два пъти.
    const prekasvach = new AbortController();

    void zashtoNeSePokazva(fayl.url, prekasvach.signal).then((problem) => {
      if (prekasvach.signal.aborted) {
        return;
      }

      onLipsva(problem.lipsva);
      setPrichina(
        problem.lipsva && mozheDaIztriva
          ? `${problem.prichina} Изтрий записа и качи снимката отново.`
          : problem.prichina,
      );
    });

    return () => prekasvach.abort();
  }, [padna, fayl.url, mozheDaIztriva, onLipsva]);

  if (padna) {
    return (
      <div ref={ramka} className="mediya-detayl__ramka" tabIndex={-1}>
        <p className="mediya-detayl__ne-se-pokazva">Снимката не се показва</p>

        <p className="mediya-detayl__prichina" role="status">
          {prichina}
        </p>

        <button
          type="button"
          className="mediya-detayl__opitay"
          onClick={() => {
            // Бутонът изчезва, а фокусът му би отишъл в началото на страницата.
            ramka.current?.focus();
            setPrichina(null);
            setSOriginala(false);
            setPadna(false);
          }}
        >
          Опитай пак
        </button>
      </div>
    );
  }

  const pokazana = !sOriginala && galeriya ? galeriya : fayl;

  return (
    <div ref={ramka} className="mediya-detayl__ramka" tabIndex={-1}>
      <img
        // Ключът сменя елемента заедно с адреса: иначе докато оригиналът пътува,
        // на екрана стои счупената версия.
        key={pokazana.url}
        className="mediya-detayl__snimka"
        src={pokazana.url}
        alt={fayl.altText ?? ''}
        width={pokazana.width}
        height={pokazana.height}
        decoding="async"
        onLoad={() => onLipsva(false)}
        onError={() => {
          if (pokazana === fayl) {
            setPadna(true);
          } else {
            setSOriginala(true);
          }
        }}
      />
    </div>
  );
}

/** Свързва полето с грешката под него, за да я чуе и човек с екранен четец. */
function opisanieNaGreshka(pole: keyof Stoynosti, greshki: Record<string, string>) {
  return greshki[pole]
    ? ({ 'aria-invalid': true, 'aria-describedby': `${pole}-greshka` } as const)
    : {};
}

function Greshka({ pole, greshki }: { pole: keyof Stoynosti; greshki: Record<string, string> }) {
  if (!greshki[pole]) {
    return null;
  }

  return (
    <p id={`${pole}-greshka`} className="forma__greshka">
      {greshki[pole]}
    </p>
  );
}

function Ikona({ pat }: { pat: string }) {
  return (
    <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
      stroke="currentColor" strokeWidth={1.75} strokeLinecap="round" strokeLinejoin="round">
      <path d={pat} />
    </svg>
  );
}
