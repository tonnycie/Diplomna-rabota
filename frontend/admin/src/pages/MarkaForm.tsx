import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  iztriyMarka,
  iztriySeriya,
  redaktirayMarka,
  redaktiraySeriya,
  sazdayMarka,
  sazdaySeriya,
  vzemiMarka,
  vzemiMarkiZaIzbor,
  vzemiSeriya,
} from '../api/marki';
import type { BrandDetail, SeriesListItem } from '../api/marki';
import { kamMarka } from '../vitrina';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import { ChzvRedaktor } from './KategoriyaPoleta';
import {
  AktivnaPole,
  BanerPole,
  DolnoOpisaniePole,
  GlavnaMarkaPole,
  ImeIAdresPoleta,
  kamTyalo,
  LogoPole,
  OpisaniePole,
  otZapisa,
  PRAZNI_STOYNOSTI,
  SeoPoleta,
} from './MarkaPoleta';
import type { MarkaStoynosti } from './MarkaPoleta';
import './TaksonomiyaForma.css';

// Стойностите, преводът от записа и тялото за записване са общи с поп-ъпа
// „Добавяне на нова търговска марка“ (`MarkaPoleta`) — двете места не бива
// да се разминат. Формата добавя своето: родителя, подредбата и сериите.
type Stoynosti = MarkaStoynosti;

const PRAZNA: Stoynosti = PRAZNI_STOYNOSTI;

/** Всичко, което бутонът „Запази“ праща — за „има ли незаписана промяна“. */
interface Snimka {
  stoynosti: Stoynosti;
  roditel: string;
  sortOrder: string;
}

function snimkaOtZapisa(zapis: BrandDetail): Snimka {
  return {
    stoynosti: otZapisa(zapis),
    roditel: zapis.parentId ?? '',
    sortOrder: String(zapis.sortOrder),
  };
}

function chislo(stoynost: string): number | null {
  const izchisteno = stoynost.trim();

  if (izchisteno.length === 0) {
    return null;
  }

  const stoynostta = Number(izchisteno);

  return Number.isFinite(stoynostta) ? stoynostta : null;
}

export function MarkaForm() {
  const { id } = useParams();
  const navigirai = useNavigate();
  const kesh = useQueryClient();

  const nova = !id;

  const [stoynosti, setStoynosti] = useState<Stoynosti>(PRAZNA);
  const [roditel, setRoditel] = useState('');
  const [sortOrder, setSortOrder] = useState('');
  const [nachalni, setNachalni] = useState<Snimka>({
    stoynosti: PRAZNA,
    roditel: '',
    sortOrder: '',
  });
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('osnovni');
  const [seriyaVDialog, setSeriyaVDialog] = useState<{ otvoren: boolean; id: string | null }>({
    otvoren: false,
    id: null,
  });
  const [zaIztrivane, setZaIztrivane] = useState(false);

  const zapis = useQuery({
    queryKey: ['marka', id],
    queryFn: () => vzemiMarka(id ?? ''),
    enabled: !nova,
  });

  // Целият списък за падащото „Главна марка“ — както в поп-ъпа.
  const marki = useQuery({
    queryKey: ['marki', 'za-izbor'],
    queryFn: vzemiMarkiZaIzbor,
  });

  useEffect(() => {
    if (zapis.data) {
      const snimka = snimkaOtZapisa(zapis.data);

      setStoynosti(snimka.stoynosti);
      setRoditel(snimka.roditel);
      setSortOrder(snimka.sortOrder);
      setNachalni(snimka);
    }
  }, [zapis.data]);

  const promeneno = useMemo(
    () => JSON.stringify({ stoynosti, roditel, sortOrder }) !== JSON.stringify(nachalni),
    [stoynosti, roditel, sortOrder, nachalni],
  );

  function postavi(promyana: Partial<Stoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));

    // Грешката по полето пада при първото пипане: оставена на екрана, тя
    // твърди нещо за текст, който вече не е там. ЧЗВ грешките са с ключове
    // по редове (faqs[0].Question) — падат всичките при пипане на списъка.
    setPoPoleta((predishni) => {
      const klyuchove = Object.keys(promyana);
      const novi = { ...predishni };
      let imaPromyana = false;

      for (const klyuch of Object.keys(novi)) {
        if (klyuchove.includes(klyuch) || (klyuch.startsWith('faqs') && klyuchove.includes('faqs'))) {
          delete novi[klyuch];
          imaPromyana = true;
        }
      }

      return imaPromyana ? novi : predishni;
    });
  }

  const zapazi = useMutation({
    mutationFn: () => {
      const telo = {
        ...kamTyalo(stoynosti),
        parentId: roditel === '' ? null : roditel,
      };

      return nova
        ? sazdayMarka(telo)
        : redaktirayMarka(id ?? '', { ...telo, sortOrder: chislo(sortOrder) });
    },
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      setNachalni(snimkaOtZapisa(rezultat));

      await kesh.invalidateQueries({ queryKey: ['marki'] });

      if (nova) {
        // Новата марка отива на своя екран, не в списъка: сериите се
        // добавят веднага след записа и са точно там.
        navigirai(`/marki/${rezultat.id}`, { replace: true });
      } else {
        await kesh.invalidateQueries({ queryKey: ['marka', id] });
      }
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Марката я няма — някой я е изтрил междувременно.'));
    },
  });

  const iztrivaneNaMarka = useMutation({
    mutationFn: () => iztriyMarka(id ?? ''),
    onSuccess: async () => {
      await kesh.invalidateQueries({ queryKey: ['marki'] });
      navigirai('/marki');
    },
    onError: (greshka) => {
      setZaIztrivane(false);
      setProblem(opishiGreshka(greshka, 'Марката вече я няма.'));
    },
  });

  const iztrivaneNaSeriya = useMutation({
    mutationFn: (seriyaId: string) => iztriySeriya(seriyaId),
    onSuccess: async () => {
      setProblem(null);
      await kesh.invalidateQueries({ queryKey: ['marka', id] });
      await kesh.invalidateQueries({ queryKey: ['marki'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Серията вече я няма.')),
  });

  if (!nova && zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nova && zapis.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(zapis.error, 'Такава марка няма. Може да е изтрита, докато екранът е бил отворен.')}
      </p>
    );
  }

  const serii: SeriesListItem[] = zapis.data?.series ?? [];

  // Марка със свои подмарки не може сама да стане подмарка — падащото е
  // заключено с обяснение, вместо сървърът да отказва след „Запази“.
  const imaPodmarki = !nova && (marki.data ?? []).some((red) => red.parentId === id);

  const greshkiVOsnovni = [
    'name',
    'slug',
    'parentId',
    'description',
    'logoMediaAssetId',
    'bannerMediaAssetId',
    'sortOrder',
  ].filter((pole) => pole in poPoleta).length;

  // Грешките по ЧЗВ редовете идват с ключове faqs[0].Question — броят се по
  // представката, за да светне табът, където и да е сбърканият ред.
  const greshkiVSadarzhanie = ['bottomDescription', 'faqTitle']
    .filter((pole) => pole in poPoleta).length
    + Object.keys(poPoleta).filter((pole) => pole.startsWith('faqs')).length;

  const greshkiVSeo = ['metaTitle', 'metaDescription'].filter((pole) => pole in poPoleta).length;

  // Полетата са общите с поп-ъпа „Добавяне на нова търговска марка“
  // (`MarkaPoleta`) — двете места не бива да се разминат.
  const osnovni = (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <ImeIAdresPoleta
        stoynosti={stoynosti}
        poPoleta={poPoleta}
        onPromyana={postavi}
        nova={nova}
      />

      <GlavnaMarkaPole
        redove={marki.data ?? []}
        stoynost={roditel}
        bezSebeSi={id}
        zaklyuchena={imaPodmarki}
        poPoleta={poPoleta}
        onPromyana={(stoynost) => {
          setRoditel(stoynost);
          setPoPoleta((predishni) => {
            if (!('parentId' in predishni)) {
              return predishni;
            }

            const novi = { ...predishni };

            delete novi.parentId;

            return novi;
          });
        }}
      />

      <OpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      {/* Банерът е до логото: двете снимки на марката са едно до друго. */}
      <LogoPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
      <BanerPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      {!nova && (
        <Pole
          id="podredba"
          label="Подредба"
          hint="По-малкото число е по-напред. Празно значи „остави както е“."
          error={poPoleta.sortOrder}
        >
          {(rekviziti) => (
            <input
              {...rekviziti}
              className="forma__vhod"
              type="number"
              min={0}
              value={sortOrder}
              onChange={(event) => setSortOrder(event.target.value)}
            />
          )}
        </Pole>
      )}

      <AktivnaPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      {!nova && (
        <div className="taks-forma__opasna-zona">
          <h2>Изтриване</h2>
          <p>
            Марка с подмарки, серии или продукти не се трие — сървърът отказва,
            за да не изчезне поддървото ѝ. Ако просто не бива да се вижда,
            махни отметката „Активна“.
          </p>

          <button
            type="button"
            className="taks-forma__opasen"
            disabled={iztrivaneNaMarka.isPending}
            onClick={() => setZaIztrivane(true)}
          >
            Изтрий марката
          </button>
        </div>
      )}
    </>
  );

  // Долното описание и ЧЗВ са в свой таб: двете са дълго съдържание и в
  // „Основни“ биха избутали снимките и флага извън екрана (като категориите).
  const sadarzhanie = (
    <>
      <DolnoOpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
      <ChzvRedaktor stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
    </>
  );

  const seo = (
    <>
      <SeoPoleta stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      <p className="forma__podskazka">
        Адресът на витрината ще е <code>/marka/{stoynosti.slug || '…'}</code>
        {!nova && stoynosti.slug !== '' && (
          <>
            {' · '}
            <a href={kamMarka(stoynosti.slug)} target="_blank" rel="noreferrer">
              Виж в магазина
            </a>
          </>
        )}
      </p>
    </>
  );

  const seriiTab = nova ? (
    <p className="forma__podskazka">
      Сериите се добавят след записа на марката: серия без марка няма смисъл.
    </p>
  ) : (
    <>
      {serii.length === 0 ? (
        <p className="forma__podskazka">
          Още няма серии. „Jotter“, „Sonnet“, „Duofold“ — нивата на престиж в рамките
          на марката.
        </p>
      ) : (
        <ul className="taks-forma__spisak">
          {serii.map((seriya) => (
            <li key={seriya.id} className="taks-forma__red">
              <span className="taks-forma__red-ime">{seriya.name}</span>
              <span className="taks-forma__red-adres">
                /marka/{stoynosti.slug}/{seriya.slug}
              </span>

              {!seriya.isActive && (
                <span className="taks-forma__red-adres" style={{ color: 'var(--error)' }}>
                  скрита
                </span>
              )}

              <span className="taks-forma__red-butoni">
                <button
                  type="button"
                  className="forma__but"
                  onClick={() => setSeriyaVDialog({ otvoren: true, id: seriya.id })}
                >
                  Промени
                </button>

                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  disabled={iztrivaneNaSeriya.isPending}
                  onClick={() => iztrivaneNaSeriya.mutate(seriya.id)}
                >
                  Изтрий
                </button>
              </span>
            </li>
          ))}
        </ul>
      )}

      <button
        type="button"
        className="forma__but"
        onClick={() => setSeriyaVDialog({ otvoren: true, id: null })}
      >
        Нова серия
      </button>
    </>
  );

  const tabove: FormTab[] = [
    { id: 'osnovni', label: 'Основни', errors: greshkiVOsnovni, content: osnovni },
    { id: 'sadarzhanie', label: 'Съдържание', errors: greshkiVSadarzhanie, content: sadarzhanie },
    { id: 'seo', label: 'SEO', errors: greshkiVSeo, content: seo },
    { id: 'serii', label: `Серии (${nova ? 0 : serii.length})`, content: seriiTab },
  ];

  return (
    <>
      <FormPage
        title={nova ? 'Нова марка' : stoynosti.name}
        description={nova
          ? 'Parker, Waterman, Lamy. Сериите се добавят след записа.'
          : `${serii.length} серии · /marka/${stoynosti.slug}`}
        tabs={tabove}
        activeTab={tab}
        onTabChange={setTab}
        dirty={promeneno}
        saving={zapazi.isPending}
        onSave={() => zapazi.mutate()}
        onCancel={() => navigirai('/marki')}
      />

      <SeriyaDialog
        markaId={id ?? ''}
        seriyaId={seriyaVDialog.id}
        otvoren={seriyaVDialog.otvoren}
        onZatvori={() => setSeriyaVDialog({ otvoren: false, id: null })}
        onZapisana={async () => {
          setSeriyaVDialog({ otvoren: false, id: null });
          await kesh.invalidateQueries({ queryKey: ['marka', id] });
          await kesh.invalidateQueries({ queryKey: ['marki'] });
        }}
      />

      <PotvardiIztrivane
        otvoren={zaIztrivane}
        imeNaMarkata={stoynosti.name}
        braySerii={serii.length}
        raboti={iztrivaneNaMarka.isPending}
        onZatvori={() => setZaIztrivane(false)}
        onPotvardi={() => iztrivaneNaMarka.mutate()}
      />
    </>
  );
}

function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

interface SeriyaStoynosti {
  name: string;
  slug: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  imageMediaAssetId: string | null;
  sortOrder: string;
  isActive: boolean;
}

const PRAZNA_SERIYA: SeriyaStoynosti = {
  name: '',
  slug: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  imageMediaAssetId: null,
  sortOrder: '',
  isActive: true,
};

interface SeriyaDialogProps {
  markaId: string;
  seriyaId: string | null;
  otvoren: boolean;
  onZatvori: () => void;
  onZapisana: () => void;
}

/**
 * Серията се редактира в диалог, не на свой екран: тя е част от марката и
 * има пет полета. Отделен адрес би значел да се връщаш през списъка всеки
 * път, когато добавяш трета серия.
 */
function SeriyaDialog({ markaId, seriyaId, otvoren, onZatvori, onZapisana }: SeriyaDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [stoynosti, setStoynosti] = useState<SeriyaStoynosti>(PRAZNA_SERIYA);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  const zapis = useQuery({
    queryKey: ['seriya', seriyaId],
    queryFn: () => vzemiSeriya(seriyaId ?? ''),
    enabled: otvoren && seriyaId !== null,
  });

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  // Нова серия: чист лист при всяко отваряне, иначе последната остава в
  // полетата и изглежда, че диалогът предлага да я създаде пак.
  useEffect(() => {
    if (otvoren && seriyaId === null) {
      setStoynosti(PRAZNA_SERIYA);
      setPoPoleta({});
      setProblem(null);
    }
  }, [otvoren, seriyaId]);

  useEffect(() => {
    if (zapis.data) {
      setStoynosti({
        name: zapis.data.name,
        slug: zapis.data.slug,
        description: zapis.data.description ?? '',
        metaTitle: zapis.data.metaTitle ?? '',
        metaDescription: zapis.data.metaDescription ?? '',
        imageMediaAssetId: zapis.data.imageMediaAssetId,
        sortOrder: String(zapis.data.sortOrder),
        isActive: zapis.data.isActive,
      });
    }
  }, [zapis.data]);

  function postavi(promyana: Partial<SeriyaStoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));
  }

  const zapazi = useMutation({
    mutationFn: () => {
      const telo = {
        name: stoynosti.name,
        slug: prazno(stoynosti.slug),
        description: prazno(stoynosti.description),
        metaTitle: prazno(stoynosti.metaTitle),
        metaDescription: prazno(stoynosti.metaDescription),
        imageMediaAssetId: stoynosti.imageMediaAssetId,
        isActive: stoynosti.isActive,
      };

      return seriyaId === null
        ? sazdaySeriya(markaId, telo)
        : redaktiraySeriya(seriyaId, { ...telo, sortOrder: chislo(stoynosti.sortOrder) });
    },
    onSuccess: () => {
      setProblem(null);
      setPoPoleta({});
      onZapisana();
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Серията я няма — някой я е изтрил междувременно.'));
    },
  });

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label={seriyaId === null ? 'Нова серия' : 'Промяна на серия'}
    >
      <h2>{seriyaId === null ? 'Нова серия' : stoynosti.name || 'Серия'}</h2>

      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <Pole id="seriya-ime" label="Име" required error={poPoleta.name}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.name}
            onChange={(event) => postavi({ name: event.target.value })}
            maxLength={200}
          />
        )}
      </Pole>

      <Pole
        id="seriya-slug"
        label="Адрес"
        hint="Уникален в рамките на марката: „Classic“ може да е и на друга марка."
        error={poPoleta.slug}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.slug}
            onChange={(event) => postavi({ slug: event.target.value })}
            maxLength={200}
            placeholder="по избор"
          />
        )}
      </Pole>

      <Pole id="seriya-opisanie" label="Описание" error={poPoleta.description}>
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.description}
            onChange={(event) => postavi({ description: event.target.value })}
            maxLength={8000}
          />
        )}
      </Pole>

      <PoleSnimka
        label="Снимка"
        izbrano={stoynosti.imageMediaAssetId}
        error={poPoleta.imageMediaAssetId}
        onSmyana={(izbrano) => postavi({ imageMediaAssetId: izbrano })}
      />

      <Pole id="seriya-meta-zaglavie" label="SEO заглавие" error={poPoleta.metaTitle}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.metaTitle}
            onChange={(event) => postavi({ metaTitle: event.target.value })}
            maxLength={200}
          />
        )}
      </Pole>

      <Pole id="seriya-meta-opisanie" label="SEO описание" error={poPoleta.metaDescription}>
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={2}
            value={stoynosti.metaDescription}
            onChange={(event) => postavi({ metaDescription: event.target.value })}
            maxLength={400}
          />
        )}
      </Pole>

      <div className="forma__pole">
        <label className="taks-forma__kutiyka">
          <input
            type="checkbox"
            checked={stoynosti.isActive}
            onChange={(event) => postavi({ isActive: event.target.checked })}
          />
          Активна
        </label>
      </div>

      <div className="taks-forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Откажи
        </button>

        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={zapazi.isPending}
          onClick={() => zapazi.mutate()}
        >
          {zapazi.isPending ? 'Записване…' : 'Запази'}
        </button>
      </div>
    </dialog>
  );
}

interface PotvardiIztrivaneProps {
  otvoren: boolean;
  imeNaMarkata: string;
  braySerii: number;
  raboti: boolean;
  onZatvori: () => void;
  onPotvardi: () => void;
}

function PotvardiIztrivane({
  otvoren,
  imeNaMarkata,
  braySerii,
  raboti,
  onZatvori,
  onPotvardi,
}: PotvardiIztrivaneProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label="Изтриване на марка"
    >
      <h2>Изтриване на „{imeNaMarkata}“</h2>

      <p className="forma__podskazka">
        {braySerii > 0
          ? `Марката има ${braySerii} серии. Сървърът ще откаже — изтрий първо тях.`
          : 'Изтриването е окончателно.'}
      </p>

      <div className="taks-forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Откажи
        </button>

        <button
          type="button"
          className="taks-forma__opasen"
          disabled={raboti}
          onClick={onPotvardi}
        >
          {raboti ? 'Изтрива…' : 'Изтрий'}
        </button>
      </div>
    </dialog>
  );
}
