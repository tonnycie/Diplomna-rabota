import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  TAVAN_OPISANIE,
  TAVAN_ZAGLAVIE,
  vidStranicaPaleno,
  vzemiPregled,
  vzemiSeoNastroyki,
  zabranyavaVsichko,
  zapishiSeoNastroyki,
} from '../api/seo';
import type { SeoSettings, SeoTemplateItem } from '../api/seo';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';
import { FormPage } from '../components/templates/FormPage';

import './Nastroyki.css';

interface ShablonChernova {
  title: string;
  description: string;
}

interface Chernova {
  shabloni: Record<string, ShablonChernova>;
  alternateName: string;
  canonicalOrigin: string;
  legalName: string;
  vatId: string;
  logoMediaAssetId: string | null;
  city: string;
  postalCode: string;
  country: string;

  /** Профилите, по един на ред — така се пазят и на сървъра. */
  sameAs: string;

  robotsTxt: string;
  indexDrafts: boolean;
  indexFiltered: boolean;
}

const PRAZEN_SHABLON: ShablonChernova = { title: '', description: '' };

function otNastroyki(nastroyki: SeoSettings): Chernova {
  const shabloni: Record<string, ShablonChernova> = {};

  for (const shablon of nastroyki.templates) {
    shabloni[shablon.kind] = { title: shablon.title, description: shablon.description };
  }

  return {
    shabloni,
    alternateName: nastroyki.site.alternateName ?? '',
    canonicalOrigin: nastroyki.site.canonicalOrigin ?? '',
    legalName: nastroyki.organization.legalName ?? '',
    vatId: nastroyki.organization.vatId ?? '',
    logoMediaAssetId: nastroyki.organization.logoMediaAssetId,
    city: nastroyki.organization.city ?? '',
    postalCode: nastroyki.organization.postalCode ?? '',
    country: nastroyki.organization.country ?? '',
    sameAs: nastroyki.organization.sameAs.join('\n'),
    robotsTxt: nastroyki.robotsTxt,
    indexDrafts: nastroyki.indexDrafts,
    indexFiltered: nastroyki.indexFiltered,
  };
}

function praznoToNull(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

export function SeoNastroykiPage() {
  const opashka = useQueryClient();

  const [tab, setTab] = useState('shabloni');
  const [chernova, setChernova] = useState<Chernova | null>(null);
  const [osnova, setOsnova] = useState<string>('');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [potvardeno, setPotvardeno] = useState(false);
  const [pregledanVid, setPregledanVid] = useState('Product');

  const nastroyki = useQuery({ queryKey: ['seo-nastroyki'], queryFn: vzemiSeoNastroyki });

  // Черновата се пълни веднъж, при първото зареждане: инак всяко опресняване
  // би изтрило онова, което човекът пише в момента.
  useEffect(() => {
    if (nastroyki.data && chernova === null) {
      const nachalna = otNastroyki(nastroyki.data);

      setChernova(nachalna);
      setOsnova(JSON.stringify(nachalna));
    }
  }, [nastroyki.data, chernova]);

  const zapis = useMutation({
    mutationFn: (stoynosti: Chernova) =>
      zapishiSeoNastroyki({
        templates: Object.entries(stoynosti.shabloni).map(([kind, shablon]) => ({
          kind,
          title: shablon.title,
          description: shablon.description,
        })),
        alternateName: praznoToNull(stoynosti.alternateName),
        canonicalOrigin: praznoToNull(stoynosti.canonicalOrigin),
        legalName: praznoToNull(stoynosti.legalName),
        vatId: praznoToNull(stoynosti.vatId),
        logoMediaAssetId: stoynosti.logoMediaAssetId,
        city: praznoToNull(stoynosti.city),
        postalCode: praznoToNull(stoynosti.postalCode),
        country: praznoToNull(stoynosti.country),
        sameAs: stoynosti.sameAs
          .split('\n')
          .map((red) => red.trim())
          .filter((red) => red.length > 0),
        robotsTxt: praznoToNull(stoynosti.robotsTxt),
        indexDrafts: stoynosti.indexDrafts,
        indexFiltered: stoynosti.indexFiltered,
        confirmRobotsBlocksAll: potvardeno,
      }),
    onSuccess: (zapisani) => {
      const nova = otNastroyki(zapisani);

      setChernova(nova);
      setOsnova(JSON.stringify(nova));
      setPoPoleta({});
      setProblem(null);
      setPotvardeno(false);

      // Прегледът идва от сървъра и показва ЗАПИСАНОТО — след запис трябва
      // да се прочете наново, инак показва стария шаблон.
      void opashka.invalidateQueries({ queryKey: ['seo-nastroyki'] });
      void opashka.invalidateQueries({ queryKey: ['seo-pregled'] });
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka));
    },
  });

  if (nastroyki.isPending || chernova === null) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (nastroyki.error || !nastroyki.data) {
    return (
      <p className="taks-forma__problem" role="alert">
        {opishiGreshka(nastroyki.error)}
      </p>
    );
  }

  const danni = nastroyki.data;
  const dirty = JSON.stringify(chernova) !== osnova;

  // FluentValidation връща грешките на шаблоните с НОМЕР, не с вид:
  // `Templates[0].Title`. Номерът е редът, в който заявката ги праща.
  const redNaShablonite = Object.keys(chernova.shabloni);
  const blokira = zabranyavaVsichko(chernova.robotsTxt);

  function postavi(chast: Partial<Chernova>) {
    setChernova((predishna) => (predishna === null ? predishna : { ...predishna, ...chast }));
  }

  function postaviShablon(kind: string, chast: Partial<ShablonChernova>) {
    setChernova((predishna) => {
      if (predishna === null) {
        return predishna;
      }

      const tekusht = predishna.shabloni[kind] ?? PRAZEN_SHABLON;

      return {
        ...predishna,
        shabloni: { ...predishna.shabloni, [kind]: { ...tekusht, ...chast } },
      };
    });
  }

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <FormPage
        title="SEO"
        description="Шаблоните важат за целия магазин: продукт без свое мета заглавие го получава оттук. Дължините се казват, не се налагат — Google пренаписва заглавия и описания сам."
        tabs={[
          {
            id: 'shabloni',
            label: 'Шаблони',
            content: (
              <>
                {danni.templates.map((shablon) => (
                  <ShablonBlok
                    key={shablon.kind}
                    shablon={shablon}
                    nomer={redNaShablonite.indexOf(shablon.kind)}
                    stoynosti={chernova.shabloni[shablon.kind] ?? PRAZEN_SHABLON}
                    greshki={poPoleta}
                    onSmyana={(chast) => postaviShablon(shablon.kind, chast)}
                  />
                ))}

                <Preglet vid={pregledanVid} vidove={danni.templates} onSmyana={setPregledanVid} />
              </>
            ),
          },
          {
            id: 'magazin',
            label: 'Магазин',
            content: (
              <>
                <p className="forma__podskazka" style={{ marginTop: 0 }}>
                  Влиза в разметката `Organization` и `WebSite`. Името, девизът,
                  имейлът, телефонът и адресът идват от общите настройки на
                  сайта — тук е онова, което търсачката иска допълнително.
                </p>

                <Pole
                  id="seo-vtoro-ime"
                  label="Второ име"
                  hint={`Как още наричат магазина. Основното име е „${danni.site.name}“.`}
                  error={poPoleta.alternateName}
                >
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.alternateName}
                      onChange={(event) => postavi({ alternateName: event.target.value })}
                      maxLength={200}
                    />
                  )}
                </Pole>

                <Pole
                  id="seo-proizhod"
                  label="Каноничен произход"
                  hint="Само схема и домейн: https://pero.bg. Празно значи „вземи го от заявката“ — вярно в развойна среда, но зад посредник без X-Forwarded-Proto заявката лъже за схемата."
                  error={poPoleta.canonicalOrigin}
                >
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.canonicalOrigin}
                      onChange={(event) => postavi({ canonicalOrigin: event.target.value })}
                      maxLength={200}
                      placeholder="https://pero.bg"
                    />
                  )}
                </Pole>

                <Pole id="seo-pravno-ime" label="Правно име" error={poPoleta.legalName}>
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.legalName}
                      onChange={(event) => postavi({ legalName: event.target.value })}
                      maxLength={200}
                      placeholder={`${danni.site.name} ЕООД`}
                    />
                  )}
                </Pole>

                <Pole id="seo-dds" label="ДДС номер" error={poPoleta.vatId}>
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.vatId}
                      onChange={(event) => postavi({ vatId: event.target.value })}
                      maxLength={50}
                      placeholder="BG123456789"
                    />
                  )}
                </Pole>

                <PoleSnimka
                  label="Лого за разметката"
                  izbrano={chernova.logoMediaAssetId}
                  hint="Google иска поне 112 × 112 px. Влиза в Organization, не в хедъра на сайта."
                  error={poPoleta.logoMediaAssetId}
                  onSmyana={(id) => postavi({ logoMediaAssetId: id })}
                />

                <Pole id="seo-grad" label="Град" error={poPoleta.city}>
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.city}
                      onChange={(event) => postavi({ city: event.target.value })}
                      maxLength={100}
                    />
                  )}
                </Pole>

                <Pole id="seo-kod" label="Пощенски код" error={poPoleta.postalCode}>
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.postalCode}
                      onChange={(event) => postavi({ postalCode: event.target.value })}
                      maxLength={20}
                    />
                  )}
                </Pole>

                <Pole
                  id="seo-darzhava"
                  label="Държава"
                  hint="Двубуквен код: BG."
                  error={poPoleta.country}
                >
                  {(rekviziti) => (
                    <input
                      {...rekviziti}
                      className="forma__vhod"
                      type="text"
                      value={chernova.country}
                      onChange={(event) => postavi({ country: event.target.value })}
                      maxLength={2}
                      placeholder="BG"
                    />
                  )}
                </Pole>

                <Pole
                  id="seo-profili"
                  label="Профили в други сайтове"
                  hint="По един адрес на ред. Влизат в sameAs и казват на търсачката, че страницата във Facebook е същият магазин."
                  error={poPoleta.sameAs}
                >
                  {(rekviziti) => (
                    <textarea
                      {...rekviziti}
                      className="forma__vhod"
                      rows={4}
                      value={chernova.sameAs}
                      onChange={(event) => postavi({ sameAs: event.target.value })}
                      placeholder={'https://facebook.com/pero\nhttps://instagram.com/pero'}
                    />
                  )}
                </Pole>
              </>
            ),
          },
          {
            id: 'indeksirane',
            label: 'Индексиране',
            content: (
              <>
                <Pole
                  id="seo-robots"
                  label="robots.txt"
                  hint="Редът със картата на сайта се добавя сам, с истинския адрес. Празно поле връща безопасното подразбиране."
                  error={poPoleta.robotsTxt}
                >
                  {(rekviziti) => (
                    <textarea
                      {...rekviziti}
                      className="forma__vhod nastr__robots"
                      value={chernova.robotsTxt}
                      onChange={(event) => postavi({ robotsTxt: event.target.value })}
                      spellCheck={false}
                    />
                  )}
                </Pole>

                {blokira && (
                  <div className="nastr__opasno">
                    <p>
                      <strong>Редът „Disallow: /“ изключва целия магазин от
                      търсачките.</strong>{' '}
                      Това е най-скъпата възможна печатна грешка в този екран:
                      позициите падат за дни и се връщат за седмици.
                    </p>

                    <label className="forma__kutiyka">
                      <input
                        type="checkbox"
                        checked={potvardeno}
                        onChange={(event) => setPotvardeno(event.target.checked)}
                      />{' '}
                      Знам какво правя — запиши го така.
                    </label>
                  </div>
                )}

                <button
                  type="button"
                  className="forma__but"
                  style={{ marginTop: 12 }}
                  onClick={() => postavi({ robotsTxt: danni.robotsDefault })}
                >
                  Върни подразбирането
                </button>

                <hr style={{ border: 0, borderTop: '1px solid var(--line)', margin: '20px 0' }} />

                <label className="forma__kutiyka">
                  <input
                    type="checkbox"
                    checked={chernova.indexDrafts}
                    onChange={(event) => postavi({ indexDrafts: event.target.checked })}
                  />{' '}
                  Индексирай и чернови
                </label>

                <p className="forma__podskazka">
                  По подразбиране изключено: чернова и свален от продажба
                  продукт носят `noindex, nofollow`.
                </p>

                <label className="forma__kutiyka">
                  <input
                    type="checkbox"
                    checked={chernova.indexFiltered}
                    onChange={(event) => postavi({ indexFiltered: event.target.checked })}
                  />{' '}
                  Индексирай филтрираните страници
                </label>

                <p className="forma__podskazka">
                  По подразбиране изключено. Google (насока за фасетна
                  навигация, декември 2024) иска филтрираните варианти да не се
                  индексират; връзките по тях пак се следват.
                </p>
              </>
            ),
          },
        ]}
        activeTab={tab}
        onTabChange={setTab}
        dirty={dirty}
        saving={zapis.isPending}
        onSave={() => zapis.mutate(chernova)}
        onCancel={() => {
          const nachalna = otNastroyki(danni);

          setChernova(nachalna);
          setOsnova(JSON.stringify(nachalna));
          setPoPoleta({});
          setProblem(null);
          setPotvardeno(false);
        }}
      />
    </>
  );
}

interface ShablonBlokProps {
  shablon: SeoTemplateItem;
  nomer: number;
  stoynosti: ShablonChernova;
  greshki: Record<string, string>;
  onSmyana: (chast: Partial<ShablonChernova>) => void;
}

/**
 * Един вид страница. Променливите идват от сървъра — два списъка биха се
 * разминали при добавяне на нов вид.
 */
function ShablonBlok({ shablon, nomer, stoynosti, greshki, onSmyana }: ShablonBlokProps) {
  const zaglavie = stoynosti.title || shablon.titleDefault;
  const opisanie = stoynosti.description || shablon.descriptionDefault;

  return (
    <section className="nastr__shablon">
      <div className="nastr__shablon-glava">
        <h3>{vidStranicaPaleno(shablon.kind)}</h3>
      </div>

      <ul className="nastr__promenlivi">
        {shablon.variables.map((promenliva) => (
          <li key={promenliva} className="nastr__promenliva">{`{{${promenliva}}}`}</li>
        ))}
      </ul>

      <Pole
        id={`shablon-${shablon.kind}-zaglavie`}
        label="Заглавие"
        hint={`Празно значи „${shablon.titleDefault}“.`}
        error={greshki[`templates[${nomer}].Title`]}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.title}
            onChange={(event) => onSmyana({ title: event.target.value })}
            maxLength={200}
            placeholder={shablon.titleDefault}
          />
        )}
      </Pole>

      <Broyach dalzhina={zaglavie.length} tavan={TAVAN_ZAGLAVIE} />

      {shablon.descriptionDefault.length > 0 && (
        <>
          <Pole
            id={`shablon-${shablon.kind}-opisanie`}
            label="Описание"
            hint={`Празно значи „${shablon.descriptionDefault}“.`}
            error={greshki[`templates[${nomer}].Description`]}
          >
            {(rekviziti) => (
              <textarea
                {...rekviziti}
                className="forma__vhod"
                rows={2}
                value={stoynosti.description}
                onChange={(event) => onSmyana({ description: event.target.value })}
                maxLength={400}
                placeholder={shablon.descriptionDefault}
              />
            )}
          </Pole>

          <Broyach dalzhina={opisanie.length} tavan={TAVAN_OPISANIE} />
        </>
      )}
    </section>
  );
}

/** Броячът казва, не налага (Р58). */
function Broyach({ dalzhina, tavan }: { dalzhina: number; tavan: number }) {
  const dalgo = dalzhina > tavan;

  return (
    <p className={dalgo ? 'nastr__broyach nastr__broyach--dalgo' : 'nastr__broyach'}>
      {dalzhina} знака
      {dalgo && ` — над ${tavan}, Google вероятно ще го пренапише`}
    </p>
  );
}

interface PregletProps {
  vid: string;
  vidove: SeoTemplateItem[];
  onSmyana: (vid: string) => void;
}

/**
 * Как ще изглежда резултатът. С истински запис, не с „{{name}} — {{brand}}“:
 * решението дали заглавието е четимо се взима с очи.
 *
 * Показва ЗАПИСАНОТО състояние — прегледът идва от сървъра, който чете
 * настройките от базата.
 */
function Preglet({ vid, vidove, onSmyana }: PregletProps) {
  const pregled = useQuery({
    queryKey: ['seo-pregled', vid],
    queryFn: () => vzemiPregled(vid),
    retry: false,
  });

  return (
    <section style={{ marginTop: 24, borderTop: '1px solid var(--line)', paddingTop: 16 }}>
      <h3 style={{ fontSize: 15, margin: '0 0 8px' }}>Как изглежда в търсачката</h3>

      <select
        className="forma__vhod"
        style={{ maxWidth: 240 }}
        value={vid}
        aria-label="Вид страница за преглед"
        onChange={(event) => onSmyana(event.target.value)}
      >
        {vidove.map((shablon) => (
          <option key={shablon.kind} value={shablon.kind}>
            {vidStranicaPaleno(shablon.kind)}
          </option>
        ))}
      </select>

      {pregled.isPending && <p className="forma__podskazka">Зареждане…</p>}

      {pregled.error && (
        <p className="forma__podskazka">
          Няма запис за преглед от този вид. Създай един и се върни тук.
        </p>
      )}

      {pregled.data && (
        <div className="nastr__preglet">
          <p className="nastr__preglet-adres">{pregled.data.path}</p>
          <p className="nastr__preglet-zaglavie">{pregled.data.title}</p>
          <p className="nastr__preglet-opisanie">{pregled.data.description}</p>

          <p className="nastr__preglet-otkade">
            {pregled.data.name} ·{' '}
            {pregled.data.titleFromTemplate ? 'заглавие от шаблона' : 'свое мета заглавие'} ·{' '}
            {pregled.data.descriptionFromTemplate ? 'описание от шаблона' : 'свое мета описание'}
          </p>
        </div>
      )}
    </section>
  );
}
