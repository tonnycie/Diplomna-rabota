import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  iztriyTag,
  redaktirayTag,
  sazdayTag,
  vzemiTag,
  vidPaleno,
  VIDOVE_SPISAK,
  VIDOVE_TAG,
} from '../api/tagove';
import type { TagDetail } from '../api/tagove';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import './TaksonomiyaForma.css';

interface Stoynosti {
  kind: string;
  name: string;
  slug: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  imageMediaAssetId: string | null;
  sortOrder: string;
  isActive: boolean;
}

const PRAZEN: Stoynosti = {
  kind: 'Occasion',
  name: '',
  slug: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  imageMediaAssetId: null,
  sortOrder: '',
  isActive: true,
};

function otZapisa(zapis: TagDetail): Stoynosti {
  return {
    kind: zapis.kind,
    name: zapis.name,
    slug: zapis.slug,
    description: zapis.description ?? '',
    metaTitle: zapis.metaTitle ?? '',
    metaDescription: zapis.metaDescription ?? '',
    imageMediaAssetId: zapis.imageMediaAssetId,
    sortOrder: String(zapis.sortOrder),
    isActive: zapis.isActive,
  };
}

function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

function chislo(stoynost: string): number | null {
  const izchisteno = stoynost.trim();

  if (izchisteno.length === 0) {
    return null;
  }

  const stoynostta = Number(izchisteno);

  return Number.isFinite(stoynostta) ? stoynostta : null;
}

export function TagForm() {
  const { id } = useParams();
  const navigirai = useNavigate();
  const kesh = useQueryClient();

  const nov = !id;

  const [stoynosti, setStoynosti] = useState<Stoynosti>(PRAZEN);
  const [nachalni, setNachalni] = useState<Stoynosti>(PRAZEN);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('osnovni');
  const [zaIztrivane, setZaIztrivane] = useState(false);

  const zapis = useQuery({
    queryKey: ['tag', id],
    queryFn: () => vzemiTag(id ?? ''),
    enabled: !nov,
  });

  useEffect(() => {
    if (zapis.data) {
      const stoynostite = otZapisa(zapis.data);

      setStoynosti(stoynostite);
      setNachalni(stoynostite);
    }
  }, [zapis.data]);

  const promeneno = useMemo(
    () => JSON.stringify(stoynosti) !== JSON.stringify(nachalni),
    [stoynosti, nachalni],
  );

  function postavi(promyana: Partial<Stoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));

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

  const zapazi = useMutation({
    mutationFn: () => {
      const telo = {
        kind: stoynosti.kind,
        name: stoynosti.name,
        slug: prazno(stoynosti.slug),
        description: prazno(stoynosti.description),
        metaTitle: prazno(stoynosti.metaTitle),
        metaDescription: prazno(stoynosti.metaDescription),
        imageMediaAssetId: stoynosti.imageMediaAssetId,
        isActive: stoynosti.isActive,
      };

      return nov
        ? sazdayTag(telo)
        : redaktirayTag(id ?? '', { ...telo, sortOrder: chislo(stoynosti.sortOrder) });
    },
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      setNachalni(otZapisa(rezultat));

      await kesh.invalidateQueries({ queryKey: ['tagove'] });

      if (nov) {
        navigirai('/tagove');
      } else {
        await kesh.invalidateQueries({ queryKey: ['tag', id] });
      }
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Тагът го няма — някой го е изтрил междувременно.'));
    },
  });

  const iztrivane = useMutation({
    mutationFn: () => iztriyTag(id ?? ''),
    onSuccess: async () => {
      await kesh.invalidateQueries({ queryKey: ['tagove'] });
      navigirai('/tagove');
    },
    onError: (greshka) => {
      setZaIztrivane(false);
      setProblem(opishiGreshka(greshka, 'Тагът вече го няма.'));
    },
  });

  if (!nov && zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nov && zapis.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(zapis.error, 'Такъв таг няма. Може да е изтрит, докато екранът е бил отворен.')}
      </p>
    );
  }

  const svoboden = stoynosti.kind === 'Free';

  const greshkiVOsnovni = ['kind', 'name', 'slug', 'description', 'imageMediaAssetId', 'sortOrder']
    .filter((pole) => pole in poPoleta).length;

  const greshkiVSeo = ['metaTitle', 'metaDescription'].filter((pole) => pole in poPoleta).length;

  const osnovni = (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <Pole
        id="vid"
        label="Вид"
        required
        hint="Видът влиза в адреса. Смяната му записва 301 от стария адрес."
        error={poPoleta.kind}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.kind}
            onChange={(event) => postavi({ kind: event.target.value })}
          >
            {VIDOVE_SPISAK.map((vid) => (
              <option key={vid} value={vid}>
                {VIDOVE_TAG[vid]}
              </option>
            ))}
          </select>
        )}
      </Pole>

      <Pole id="ime" label="Име" required error={poPoleta.name}>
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
        id="slug"
        label="Адрес"
        hint={
          svoboden
            ? 'Свободният етикет няма страница на витрината: адресът му служи само вътрешно.'
            : 'Уникален в рамките на вида: „Коледа“ може да е и повод, и свободен етикет.'
        }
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
            placeholder={nov ? 'по избор' : undefined}
          />
        )}
      </Pole>

      <Pole id="opisanie" label="Описание" error={poPoleta.description}>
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
        hint="Показва се в курираните подборки „Подаръци“."
        error={poPoleta.imageMediaAssetId}
        onSmyana={(izbrano) => postavi({ imageMediaAssetId: izbrano })}
      />

      {!nov && (
        <Pole
          id="podredba"
          label="Подредба"
          hint="В рамките на вида. Празно значи „остави както е“."
          error={poPoleta.sortOrder}
        >
          {(rekviziti) => (
            <input
              {...rekviziti}
              className="forma__vhod"
              type="number"
              min={0}
              value={stoynosti.sortOrder}
              onChange={(event) => postavi({ sortOrder: event.target.value })}
            />
          )}
        </Pole>
      )}

      <div className="forma__pole">
        <label className="taks-forma__kutiyka">
          <input
            type="checkbox"
            checked={stoynosti.isActive}
            onChange={(event) => postavi({ isActive: event.target.checked })}
          />
          Активен
        </label>
      </div>

      {!nov && (
        <div className="taks-forma__opasna-zona">
          <h2>Изтриване</h2>
          <p>
            Тагът описва продукти, но не ги държи: изтриването му маха само
            етикета. В Етап 5 екранът ще показва колко продукта го носят.
          </p>

          <button
            type="button"
            className="taks-forma__opasen"
            disabled={iztrivane.isPending}
            onClick={() => setZaIztrivane(true)}
          >
            Изтрий тага
          </button>
        </div>
      )}
    </>
  );

  const seo = (
    <>
      <Pole id="meta-zaglavie" label="SEO заглавие" error={poPoleta.metaTitle}>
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

      <Pole
        id="meta-opisanie"
        label="SEO описание"
        hint="До 400 знака."
        error={poPoleta.metaDescription}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.metaDescription}
            onChange={(event) => postavi({ metaDescription: event.target.value })}
            maxLength={400}
          />
        )}
      </Pole>

      <p className="forma__podskazka">
        {zapis.data?.url
          ? <>Адресът на витрината е <code>{zapis.data.url}</code></>
          : 'Свободните етикети нямат страница на витрината, значи и SEO полетата им не се виждат никъде.'}
      </p>
    </>
  );

  const tabove: FormTab[] = [
    { id: 'osnovni', label: 'Основни', errors: greshkiVOsnovni, content: osnovni },
    { id: 'seo', label: 'SEO', errors: greshkiVSeo, content: seo },
  ];

  return (
    <>
      <FormPage
        title={nov ? 'Нов таг' : stoynosti.name}
        description={nov
          ? 'Повод, получател, професия или свободен етикет.'
          : `${vidPaleno(stoynosti.kind)} · ${zapis.data?.url ?? 'без публичен адрес'}`}
        tabs={tabove}
        activeTab={tab}
        onTabChange={setTab}
        dirty={promeneno}
        saving={zapazi.isPending}
        onSave={() => zapazi.mutate()}
        onCancel={() => navigirai('/tagove')}
      />

      <PotvardiIztrivaneNaTag
        otvoren={zaIztrivane}
        ime={stoynosti.name}
        raboti={iztrivane.isPending}
        onZatvori={() => setZaIztrivane(false)}
        onPotvardi={() => iztrivane.mutate()}
      />
    </>
  );
}

interface PotvardiProps {
  otvoren: boolean;
  ime: string;
  raboti: boolean;
  onZatvori: () => void;
  onPotvardi: () => void;
}

function PotvardiIztrivaneNaTag({ otvoren, ime, raboti, onZatvori, onPotvardi }: PotvardiProps) {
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
      aria-label="Изтриване на таг"
    >
      <h2>Изтриване на „{ime}“</h2>

      <p className="forma__podskazka">
        Изтриването е окончателно. Етикетът изчезва от всички продукти, които го носят.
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
