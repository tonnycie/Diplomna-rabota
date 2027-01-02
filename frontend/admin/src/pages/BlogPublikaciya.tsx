import { useEffect, useId, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { otmestvane } from '@shared/ostavashto';

import {
  IME_NA_SHABLONA,
  IME_NA_STATUSA,
  redaktirayPublikaciya,
  sazdayEtiket,
  sazdayKategoriya,
  sazdayPublikaciya,
  vKoshcheto,
  vzemiAvtorite,
  vzemiKategoriite,
  vzemiPublikaciya,
  vzemiVsichkiEtiketi,
  zadaiStatus,
  zashtoBezPregled,
} from '../api/blog';
import type { BlogPostDetail, BlogPostWrite, ShablonNaStatiya, StatusOtLentata } from '../api/blog';
import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { useAuth } from '../auth/AuthProvider';
import { KopiraneNaVrazkata } from '../components/KopiraneNaVrazkata';
import { IzborOtSpisak, PublikuvaneSekciya } from '../components/LentaNaZapisa';
import { PazachNaPromenite } from '../components/PazachNaPromenite';
import { ProzorecZaFaylove } from '../components/ProzorecZaFaylove';
import { VizualenRedaktor } from '../components/VizualenRedaktor';
import { imaPromeni, sley } from '../slivaneNaForma';
import { imaStranicaVMagazina, kamStatiya } from '../vitrina';
import { ProduktSekciya } from './ProduktSekciya';
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './ProduktRedaktirane.css';
import './Blog.css';

/** Полетата на формата: всичко тръгва с един бутон (Р230). */
interface Stoynosti {
  title: string;
  slug: string;
  contentHtml: string;
  categoryIds: string[];
  tagIds: string[];
  featuredImage: string;
  authorId: string;
  commentsEnabled: boolean;
  template: ShablonNaStatiya;
}

function otZapisa(zapis: BlogPostDetail | null, avtor: string): Stoynosti {
  return {
    title: zapis?.title ?? '',
    slug: zapis?.slug ?? '',
    contentHtml: zapis?.contentHtml ?? '',
    categoryIds: zapis?.categoryIds ?? [],
    tagIds: zapis?.tagIds ?? [],
    featuredImage: zapis?.featuredImage?.id ?? '',
    authorId: zapis?.authorId ?? avtor,
    commentsEnabled: zapis?.commentsEnabled ?? true,
    template: zapis?.template ?? 'Standard',
  };
}

function kamZayavka(stoynosti: Stoynosti): BlogPostWrite {
  return {
    title: stoynosti.title,
    slug: stoynosti.slug.trim() || null,
    contentHtml: stoynosti.contentHtml,
    categoryIds: stoynosti.categoryIds,
    tagIds: stoynosti.tagIds,
    featuredImageMediaAssetId: stoynosti.featuredImage || null,
    authorId: stoynosti.authorId || null,
    commentsEnabled: stoynosti.commentsEnabled,
    template: stoynosti.template,
  };
}

/** Кодовете от сървъра и полето им: отказът стои при полето си (4.2). */
const POLE_NA_OTKAZA: Record<string, keyof Stoynosti> = {
  'blog_post.slug_taken': 'slug',
  'blog_post.author_invalid': 'authorId',
  'blog_post.category_not_found': 'categoryIds',
  'blog_post.tag_not_found': 'tagIds',
  'media.not_found': 'featuredImage',
};

const NYAMA_YA = 'Публикацията я няма — някой я е изтрил междувременно.';

const CELI: { kod: StatusOtLentata; etiket: string }[] = [
  { kod: 'Published', etiket: 'Публична' },
  { kod: 'PendingReview', etiket: 'Очакваща преглед' },
  { kod: 'Draft', etiket: 'Чернова' },
  { kod: 'Private', etiket: 'Лична' },
];

/** „Добавяне на публикация“ и „Редактиране на публикация“ (4.2). */
export function BlogPublikaciya({ isNew = false }: { isNew?: boolean }) {
  const { id } = useParams();

  return isNew || !id ? <Stranica key="nova" zapis={null} clockOffset={0} /> : <SProchetena key={id} id={id} />;
}

function SProchetena({ id }: { id: string }) {
  const zapis = useQuery({ queryKey: ['blog', 'publikaciya', id], queryFn: () => vzemiPublikaciya(id) });

  if (zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!zapis.data) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(zapis.error, 'Такава публикация няма. Може да е изтрита, докато екранът е бил отворен.')}
      </p>
    );
  }

  return <Stranica zapis={zapis.data} clockOffset={otmestvane(zapis.data.serverNow, zapis.dataUpdatedAt)} />;
}

interface StranicaProps {
  zapis: BlogPostDetail | null;
  clockOffset: number;
}

function Stranica({ zapis, clockOffset }: StranicaProps) {
  const kesh = useQueryClient();
  const navigirai = useNavigate();
  const { user } = useAuth();

  const [forma, setForma] = useState(() => {
    const procheteno = otZapisa(zapis, user?.id ?? '');

    return { osnova: procheteno, stoynosti: procheteno };
  });
  const { osnova, stoynosti } = forma;
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [sazdadena, setSazdadena] = useState<string | null>(null);
  const [kam, setKam] = useState<string | null>(null);
  const [kartinka, setKartinka] = useState(false);
  const [kopirana, setKopirana] = useState<string | null>(null);
  const patuva = useRef(false);

  const promeneno = imaPromeni(osnova, stoynosti);

  /** Приема запис от сървъра, без да трие написаното, докато заявката е пътувала (Д20). */
  function priemi(novZapis: BlogPostDetail, izprateni?: Stoynosti) {
    const novi = otZapisa(novZapis, user?.id ?? '');

    setForma((predishna) => ({
      osnova: novi,
      stoynosti: sley(izprateni ?? predishna.osnova, predishna.stoynosti, novi),
    }));
  }

  useEffect(() => {
    if (zapis) {
      priemi(zapis);
    }
  }, [zapis]);

  // След създаване адресът става `/publikacii/{id}` — от ефект, когато пазачът
  // вече не вижда промени (Д21).
  useEffect(() => {
    if (sazdadena) {
      navigirai(`/publikacii/${sazdadena}`, { replace: true });
    }
  }, [sazdadena, navigirai]);

  // Към списъка след кошчето: публикацията вече е там, не тук.
  useEffect(() => {
    if (kam) {
      navigirai(kam);
    }
  }, [kam, navigirai]);

  function postavi(promyana: Partial<Stoynosti>) {
    setForma((predishna) => ({ ...predishna, stoynosti: { ...predishna.stoynosti, ...promyana } }));
    setPoPoleta((predishni) =>
      Object.fromEntries(Object.entries(predishni).filter(([pole]) => !(pole in promyana))));
  }

  function pokazhiOtkaza(greshka: unknown) {
    const greshki = greshkiPoPoleta(greshka);
    const obshto = opishiGreshka(greshka, NYAMA_YA);
    const pole = greshka instanceof ApiError ? POLE_NA_OTKAZA[greshka.code ?? ''] : undefined;

    if (pole) {
      greshki[pole] = obshto;
    }

    setPoPoleta(greshki);
    setProblem(obshto);
  }

  const zapisvane = useMutation({
    // Заявката е от изпратените стойности, не от затворената в рисуването.
    mutationFn: async ({ publikuvay, izprateni }: { publikuvay?: boolean; izprateni: Stoynosti }) =>
      zapis
        ? redaktirayPublikaciya(zapis.id, kamZayavka(izprateni))
        : sazdayPublikaciya({ ...kamZayavka(izprateni), publish: publikuvay ?? false }),
    networkMode: 'always',
    onSuccess: async (rezultat, { izprateni }) => {
      setPoPoleta({});
      setProblem(null);
      priemi(rezultat, izprateni);
      kesh.setQueryData(['blog', 'publikaciya', rezultat.id], rezultat);
      await kesh.invalidateQueries({ queryKey: ['blog', 'publikacii'] });
      await kesh.invalidateQueries({ queryKey: ['blog', 'broyachi'] });

      if (!zapis) {
        setSazdadena(rezultat.id);
      }
    },
    onError: pokazhiOtkaza,
    onSettled: () => {
      patuva.current = false;
    },
  });

  function zapishi(publikuvay?: boolean) {
    if (patuva.current) {
      return;
    }

    if (stoynosti.title.trim() === '') {
      setPoPoleta({ title: 'Напиши заглавие.' });
      setProblem('Напиши заглавие.');

      return;
    }

    patuva.current = true;
    setProblem(null);
    zapisvane.mutate({ publikuvay, izprateni: stoynosti });
  }

  const avtori = useQuery({ queryKey: ['blog', 'avtori'], queryFn: vzemiAvtorite, staleTime: 5 * 60 * 1000 });
  const stranica = zapis && imaStranicaVMagazina(zapis.status);
  const adres = zapis ? kamStatiya(zapis.slug) : null;

  return (
    <div className="prod-strana">
      <PazachNaPromenite dirty={promeneno && sazdadena === null && kam === null} />

      <header className="prod-strana__glava">
        <h1 className="prod-strana__zaglavie">
          {zapis ? 'Редактиране на публикация' : 'Добавяне на публикация'}
        </h1>
      </header>

      <div className="prod-strana__koloni">
        <div className="prod-strana__lyavo">
          <div className="prod-strana__ime">
            <label className="sr" htmlFor="zaglavie-na-publikaciyata">
              Заглавие
            </label>
            <input
              id="zaglavie-na-publikaciyata"
              className="forma__vhod prod-strana__ime-pole"
              type="text"
              placeholder="Добавяне на заглавие"
              maxLength={200}
              value={stoynosti.title}
              aria-invalid={poPoleta['title'] ? true : undefined}
              aria-describedby={poPoleta['title'] ? 'zaglavie-greshka' : undefined}
              onChange={(event) => postavi({ title: event.target.value })}
            />
            <Greshka id="zaglavie-greshka" text={poPoleta['title']} />

            {zapis && adres && (
              <p className="prod-strana__adres">
                Постоянна връзка:
                {stranica ? (
                  <a className="prod-strana__link" href={adres} target="_blank" rel="noopener">
                    {adres}
                  </a>
                ) : (
                  <span className="prod-strana__link">{adres}</span>
                )}
                <KopiraneNaVrazkata
                  adres={adres}
                  nadpis="Копиране"
                  etiket="Копиране на постоянната връзка"
                  saobshtenie="Връзката е копирана."
                  onUspeh={() => setKopirana(null)}
                  onOtkaz={() => setKopirana('Браузърът не даде да се копира. Избери адреса и го копирай ръчно.')}
                />
              </p>
            )}
            {kopirana && <p className="forma__greshka">{kopirana}</p>}
          </div>

          <ProduktSekciya title="Текст на публикацията" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['contentHtml']}>
              <VizualenRedaktor
                label="Текст на публикацията"
                value={stoynosti.contentHtml}
                saved={osnova.contentHtml}
                onChange={(contentHtml) => postavi({ contentHtml })}
                tall
                rezhim="statiya"
              />
              <Greshka text={poPoleta['contentHtml']} />
            </div>
          </ProduktSekciya>
        </div>

        <aside className="prod-strana__dyasno">
          <PublikuvaneSekciya
            zapis={zapis}
            imenaNaStatusite={IME_NA_STATUSA}
            celi={CELI}
            clockOffset={clockOffset}
            canWrite
            smeni={async (status, scheduledFor) => {
              const otgovor = await zadaiStatus(zapis!.id, status as StatusOtLentata, scheduledFor);

              priemi(otgovor);
              kesh.setQueryData(['blog', 'publikaciya', otgovor.id], otgovor);
              await kesh.invalidateQueries({ queryKey: ['blog', 'publikacii'] });
              await kesh.invalidateQueries({ queryKey: ['blog', 'broyachi'] });
            }}
            opishiOtkaz={(greshka) => ({ otkaz: opishiGreshka(greshka, NYAMA_YA), lipsi: [] })}
            nyamaGo={NYAMA_YA}
            koshche={{
              zaglavie: `Преместване на „${zapis?.title ?? ''}“ в кошчето`,
              tekst: 'Спира да се вижда в блога. Можеш да я върнеш от „Кошче“, като чернова.',
              premesti: async () => {
                await vKoshcheto([zapis!.id]);
                await kesh.invalidateQueries({ queryKey: ['blog'] });
                setKam('/publikacii');
              },
            }}
            pregled={{
              adres: stranica ? adres : null,
              podskazka: zashtoBezPregled(zapis?.status ?? 'Draft'),
            }}
            update={
              zapis ? (
                <button
                  type="button"
                  className="forma__but forma__but--glaven"
                  disabled={!promeneno || zapisvane.isPending}
                  onMouseDown={(event) => event.preventDefault()}
                  onClick={() => zapishi()}
                >
                  {zapisvane.isPending ? 'Записва…' : 'Обновяване'}
                </button>
              ) : (
                <>
                  <button
                    type="button"
                    className="forma__but"
                    disabled={zapisvane.isPending}
                    onMouseDown={(event) => event.preventDefault()}
                    onClick={() => zapishi(false)}
                  >
                    Запази като чернова
                  </button>
                  <button
                    type="button"
                    className="forma__but forma__but--glaven"
                    disabled={zapisvane.isPending}
                    onMouseDown={(event) => event.preventDefault()}
                    onClick={() => zapishi(true)}
                  >
                    {zapisvane.isPending ? 'Записва…' : 'Публикуване'}
                  </button>
                </>
              )
            }
            notes={
              <>
                <p className="prod-strana__podskazka prod-strana__uspeh" role="status">
                  {zapisvane.isSuccess && !promeneno ? 'Записано.' : ''}
                </p>
                {problem && (
                  <p className="forma__greshka" role="alert">
                    {problem}
                  </p>
                )}
              </>
            }
          />

          <ProduktSekciya title="Картинка на публикацията" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['featuredImage']}>
              {stoynosti.featuredImage ? (
                <>
                  <button
                    type="button"
                    className="blog-kartinka"
                    aria-label="Смени картинката на публикацията"
                    onClick={() => setKartinka(true)}
                  >
                    <img src={`/media/${stoynosti.featuredImage}/card`} alt="" />
                  </button>
                  <button type="button" className="prod-strana__vrazka" onClick={() => postavi({ featuredImage: '' })}>
                    Махни картинката
                  </button>
                </>
              ) : (
                <button type="button" className="prod-strana__vrazka" onClick={() => setKartinka(true)}>
                  Задаване на картинка
                </button>
              )}
              <Greshka text={poPoleta['featuredImage']} />
            </div>
          </ProduktSekciya>

          <ProduktSekciya title="Кратко име" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['slug']}>
              <label className="forma__etiket" htmlFor="kratko-ime">
                Кратко име (адрес)
              </label>
              <input
                id="kratko-ime"
                className="forma__vhod"
                type="text"
                maxLength={200}
                value={stoynosti.slug}
                aria-invalid={poPoleta['slug'] ? true : undefined}
                aria-describedby="kratko-ime-podskazka"
                onChange={(event) => postavi({ slug: event.target.value })}
              />
              <p className="prod-strana__podskazka" id="kratko-ime-podskazka">
                Празно значи „направи го от заглавието“.
                {zapis?.publishedAt && ' Старият адрес ще пренасочва към новия.'}
              </p>
              <Greshka text={poPoleta['slug']} />
            </div>
          </ProduktSekciya>

          <ProduktSekciya title="Автор" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['authorId']}>
              <label className="sr" htmlFor="avtor">
                Автор
              </label>
              <select
                id="avtor"
                className="forma__vhod"
                value={stoynosti.authorId}
                aria-invalid={poPoleta['authorId'] ? true : undefined}
                onChange={(event) => postavi({ authorId: event.target.value })}
              >
                {/* Авторът, който вече няма право, остава в менюто: записът минава. */}
                {zapis && !avtori.data?.some((avtor) => avtor.id === zapis.authorId) && (
                  <option value={zapis.authorId}>{zapis.authorName}</option>
                )}
                {!zapis && !avtori.data && <option value={stoynosti.authorId}>Зарежда…</option>}
                {avtori.data?.map((avtor) => (
                  <option key={avtor.id} value={avtor.id}>
                    {avtor.name}
                  </option>
                ))}
              </select>
              <Greshka text={poPoleta['authorId']} />
            </div>
          </ProduktSekciya>

          {/* Редът е Публикуване, Картинка, Кратко име, Автор, Шаблон, Дискусия,
              Категории, Етикети (довършване, Етап 3). */}
          <ProduktSekciya title="Шаблон" active>
            <div className="prod-strana__telo" data-greshka={poPoleta['template']}>
              <label className="sr" htmlFor="shablon">
                Шаблон
              </label>
              <select
                id="shablon"
                className="forma__vhod"
                value={stoynosti.template}
                aria-invalid={poPoleta['template'] ? true : undefined}
                onChange={(event) => postavi({ template: event.target.value as ShablonNaStatiya })}
              >
                {(Object.keys(IME_NA_SHABLONA) as ShablonNaStatiya[]).map((kod) => (
                  <option key={kod} value={kod}>
                    {IME_NA_SHABLONA[kod]}
                  </option>
                ))}
              </select>
              <Greshka text={poPoleta['template']} />
            </div>
          </ProduktSekciya>

          <ProduktSekciya title="Дискусия" active>
            <div className="prod-strana__telo">
              <label className="prod-strana__otmetka">
                <input
                  type="checkbox"
                  checked={stoynosti.commentsEnabled}
                  onChange={(event) => postavi({ commentsEnabled: event.target.checked })}
                />
                <span>Разреши коментари</span>
              </label>
              <p className="prod-strana__podskazka">
                Изключено: старите коментари остават, нови не се приемат.
              </p>
            </div>
          </ProduktSekciya>

          <Kategorii
            izbrani={stoynosti.categoryIds}
            greshka={poPoleta['categoryIds']}
            onSmyana={(categoryIds) => postavi({ categoryIds })}
          />

          <Etiketi
            izbrani={stoynosti.tagIds}
            greshka={poPoleta['tagIds']}
            onSmyana={(tagIds) => postavi({ tagIds })}
          />
        </aside>
      </div>

      <ProzorecZaFaylove
        otvoren={kartinka}
        kontekst="statiya"
        nachalno={stoynosti.featuredImage || null}
        onZatvori={() => setKartinka(false)}
        onGlavna={(mediaId) => {
          setKartinka(false);

          // Влиза във формата, не се записва веднага (4.2).
          postavi({ featuredImage: mediaId });
        }}
      />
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

interface TerminiProps {
  izbrani: string[];
  greshka?: string;
  onSmyana: (izbrani: string[]) => void;
}

/** Затворената малка форма връща фокуса на бутона „+ Добави …“, който я е отворил. */
function useFokusSledZatvaryane(otvorena: boolean) {
  const buton = useRef<HTMLButtonElement>(null);
  const beshe = useRef(false);

  useEffect(() => {
    if (beshe.current && !otvorena) {
      buton.current?.focus();
    }

    beshe.current = otvorena;
  }, [otvorena]);

  return buton;
}

function obarni(spisak: string[], id: string): string[] {
  return spisak.includes(id) ? spisak.filter((drugo) => drugo !== id) : [...spisak, id];
}

/** Категориите: отметки с отстъп по нивото, без „основна“, и „+ Добави нова категория“. */
function Kategorii({ izbrani, greshka, onSmyana }: TerminiProps) {
  const kesh = useQueryClient();
  const kategorii = useQuery({ queryKey: ['blog', 'kategorii', ''], queryFn: () => vzemiKategoriite() });

  return (
    <ProduktSekciya title="Категории" active>
      <IzborOtSpisak
        redove={kategorii.data?.map((red) => ({ id: red.id, ime: red.name, otstap: red.depth, skrit: false }))}
        neuspeh={kategorii.isLoadingError}
        neZaredeni="Категориите не се заредиха. Опресни страницата."
        prazno="Няма категории."
        izbrani={izbrani}
        greshka={greshka}
        pole="categoryIds"
        canWrite
        onCakni={(idNaRed) => onSmyana(obarni(izbrani, idNaRed))}
      />

      <NovTermin
        buton="+ Добави нова категория"
        etiket="Име на категорията"
        // Под третото ниво деца няма (BlogLimits.CategoryDepth).
        roditeli={kategorii.data?.filter((red) => red.depth < 2).map((red) => ({ id: red.id, ime: red.name, nivo: red.depth }))}
        sazday={(ime, roditel) => sazdayKategoriya({ name: ime, slug: null, description: null, parentId: roditel || null })}
        onSazdaden={async (id) => {
          await kesh.invalidateQueries({ queryKey: ['blog', 'kategorii'] });
          onSmyana([...izbrani, id]);
        }}
      />
    </ProduktSekciya>
  );
}

/** Етикетите: отметки и „+ Добави нов етикет“. */
function Etiketi({ izbrani, greshka, onSmyana }: TerminiProps) {
  const kesh = useQueryClient();
  const etiketi = useQuery({ queryKey: ['blog', 'etiketi', 'vsichki'], queryFn: vzemiVsichkiEtiketi });

  return (
    <ProduktSekciya title="Етикети" active>
      <IzborOtSpisak
        redove={etiketi.data?.map((red) => ({ id: red.id, ime: red.name, otstap: 0, skrit: false }))}
        neuspeh={etiketi.isLoadingError}
        neZaredeni="Етикетите не се заредиха. Опресни страницата."
        prazno="Няма етикети."
        izbrani={izbrani}
        greshka={greshka}
        pole="tagIds"
        canWrite
        onCakni={(idNaRed) => onSmyana(obarni(izbrani, idNaRed))}
      />

      <NovTermin
        buton="+ Добави нов етикет"
        etiket="Име на етикета"
        sazday={(ime) => sazdayEtiket({ name: ime, slug: null, description: null })}
        onSazdaden={async (id) => {
          await kesh.invalidateQueries({ queryKey: ['blog', 'etiketi'] });
          onSmyana([...izbrani, id]);
        }}
      />
    </ProduktSekciya>
  );
}

interface NovTerminProps {
  buton: string;
  etiket: string;
  /** Само при категориите: кои могат да са родител (с нивото за отстъпа). */
  roditeli?: { id: string; ime: string; nivo: number }[];
  sazday: (ime: string, roditel: string) => Promise<{ id: string }>;
  onSazdaden: (id: string) => Promise<void>;
}

/**
 * „+ Добави нова категория“ / „+ Добави нов етикет“ (4.2): малка форма под
 * отметките. Новият термин се създава веднага и се отмята; фокусът отива в
 * полето и се връща на бутона след затваряне.
 */
function NovTermin({ buton, etiket, roditeli, sazday, onSazdaden }: NovTerminProps) {
  const [otvorena, setOtvorena] = useState(false);
  const [ime, setIme] = useState('');
  const [roditel, setRoditel] = useState('');
  const id = useId();
  const vrashtane = useFokusSledZatvaryane(otvorena);

  const sazdavane = useMutation({
    mutationFn: () => sazday(ime.trim(), roditel),
    onSuccess: async (zapis) => {
      setIme('');
      setRoditel('');
      setOtvorena(false);
      await onSazdaden(zapis.id);
    },
  });

  return (
    <div className="prod-strana__telo">
      {otvorena ? (
        <form
          className="blog-nov-termin"
          onSubmit={(event) => {
            event.preventDefault();

            if (ime.trim()) {
              sazdavane.mutate();
            }
          }}
        >
          <label className="forma__etiket" htmlFor={`${id}-ime`}>
            {etiket}
          </label>
          <input
            id={`${id}-ime`}
            // Бутонът, който отвори формата, изчезва: фокусът идва тук, не в нищото.
            autoFocus
            className="forma__vhod"
            value={ime}
            maxLength={200}
            onChange={(event) => setIme(event.target.value)}
          />
          {roditeli && (
            <>
              <label className="forma__etiket" htmlFor={`${id}-roditel`}>
                Родителска категория
              </label>
              <select
                id={`${id}-roditel`}
                className="forma__vhod"
                value={roditel}
                onChange={(event) => setRoditel(event.target.value)}
              >
                <option value="">— Няма —</option>
                {roditeli.map((red) => (
                  <option key={red.id} value={red.id}>
                    {'— '.repeat(red.nivo)}
                    {red.ime}
                  </option>
                ))}
              </select>
            </>
          )}
          {sazdavane.error && <p className="forma__greshka">{opishiGreshka(sazdavane.error)}</p>}
          <div className="prod-strana__redakciya-butoni">
            <button type="submit" className="forma__but" disabled={sazdavane.isPending || !ime.trim()}>
              Добави
            </button>
            <button type="button" className="prod-strana__vrazka" onClick={() => setOtvorena(false)}>
              Отказ
            </button>
          </div>
        </form>
      ) : (
        <button ref={vrashtane} type="button" className="prod-strana__vrazka" onClick={() => setOtvorena(true)}>
          {buton}
        </button>
      )}
    </div>
  );
}
