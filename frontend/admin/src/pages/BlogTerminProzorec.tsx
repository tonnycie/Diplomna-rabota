import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';

import {
  redaktirayEtiket,
  redaktirayKategoriya,
  sazdayEtiket,
  sazdayKategoriya,
  vzemiKategoriite,
} from '../api/blog';
import type { BlogCategoryRow, BlogTagRow, BlogTermWrite } from '../api/blog';
import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { Pole } from '../components/Pole';

// Черупката е на прозореца за файлове, полетата са общите на формите — като
// „Добавяне на нова категория“ в каталога.
import '../components/templates/FormPage.css';
import '../components/ProzorecZaFaylove.css';
import './TaksonomiyaForma.css';
import './NovaKategoriyaProzorec.css';

/** Таванът на дървото (BlogLimits.CategoryDepth): под третото ниво деца няма. */
const NAY_DALBOKO = 3;

/** Кодът на отказа и полето му: отказът стои при полето си. */
const POLE_NA_OTKAZA: Record<string, string> = {
  'blog_category.slug_taken': 'slug',
  'blog_tag.slug_taken': 'slug',
  'blog_category.cycle': 'parentId',
  'blog_category.depth_limit': 'parentId',
  'blog_category.not_found': 'parentId',
};

interface Stoynosti {
  name: string;
  slug: string;
  description: string;
  parentId: string;
}

const PRAZNO: Stoynosti = { name: '', slug: '', description: '', parentId: '' };

export type BlogTermin =
  | { vid: 'kategoriya'; zapis: BlogCategoryRow | null }
  | { vid: 'etiket'; zapis: BlogTagRow | null };

interface BlogTerminProzorecProps {
  /** `null` — затворен. `zapis: null` — нов термин. */
  termin: BlogTermin | null;
  onZatvori: () => void;
  onZapisan: (ime: string, nov: boolean) => void;
}

/**
 * Единственият прозорец за добавяне и редакция на блогова категория и етикет
 * (4.3): Име, Кратко име, Родителска категория (само при категориите), Описание.
 */
export function BlogTerminProzorec({ termin, onZatvori, onZapisan }: BlogTerminProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [stoynosti, setStoynosti] = useState<Stoynosti>(PRAZNO);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  const otvoren = termin !== null;
  const kategoriya = termin?.vid === 'kategoriya';
  const nov = termin?.zapis == null;

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (termin && !node.open) {
      // Всяко отваряне започва от записа (или начисто за нов): останки от
      // предишния термин са готова грешка по невнимание.
      const zapis = termin.zapis;

      setStoynosti(
        zapis
          ? {
              name: zapis.name,
              slug: zapis.slug,
              description: zapis.description ?? '',
              parentId: termin.vid === 'kategoriya' ? (termin.zapis?.parentId ?? '') : '',
            }
          : PRAZNO,
      );
      setPoPoleta({});
      setProblem(null);
      node.showModal();
    }

    if (!termin && node.open) {
      node.close();
    }
  }, [termin]);

  const kategorii = useQuery({
    queryKey: ['blog', 'kategorii', ''],
    queryFn: () => vzemiKategoriite(),
    enabled: otvoren && kategoriya,
  });

  // Категорията не може да е под себе си или под свой наследник: тези опции
  // не се предлагат (сървърът пак казва „cycle“, ако някой ги прати).
  const zabraneni = new Set<string>();

  if (termin?.vid === 'kategoriya' && termin.zapis) {
    zabraneni.add(termin.zapis.id);

    for (const red of kategorii.data ?? []) {
      if (red.parentId && zabraneni.has(red.parentId)) {
        zabraneni.add(red.id);
      }
    }
  }

  function postavi(promyana: Partial<Stoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));
    setPoPoleta((predishni) =>
      Object.fromEntries(Object.entries(predishni).filter(([pole]) => !(pole in promyana))));
  }

  const zapis = useMutation({
    mutationFn: () => {
      const telo: BlogTermWrite = {
        name: stoynosti.name.trim(),
        slug: stoynosti.slug.trim() || null,
        description: stoynosti.description.trim() || null,
      };

      if (termin?.vid === 'kategoriya') {
        const sRoditel = { ...telo, parentId: stoynosti.parentId || null };

        return termin.zapis
          ? redaktirayKategoriya(termin.zapis.id, sRoditel)
          : sazdayKategoriya(sRoditel);
      }

      return termin?.zapis ? redaktirayEtiket(termin.zapis.id, telo) : sazdayEtiket(telo);
    },
    onSuccess: (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      onZapisan(rezultat.name, nov);
    },
    onError: (greshka) => {
      const greshki = greshkiPoPoleta(greshka);
      const obshto = opishiGreshka(
        greshka,
        kategoriya ? 'Категорията вече я няма.' : 'Етикетът вече го няма.',
      );
      const pole = greshka instanceof ApiError ? POLE_NA_OTKAZA[greshka.code ?? ''] : undefined;

      if (pole) {
        greshki[pole] = obshto;
      }

      setPoPoleta(greshki);
      setProblem(obshto);
    },
  });

  const zaglavie = kategoriya
    ? nov ? 'Добавяне на нова категория' : 'Редактиране на категория'
    : nov ? 'Добавяне на нов етикет' : 'Редактиране на етикет';

  return (
    <dialog
      ref={dialogRef}
      className="pz-faylove nk-prozorec blog-termin-prozorec"
      aria-label={zaglavie}
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">{zaglavie}</h2>

        <button type="button" className="pz-faylove__zatvori" aria-label="Затваряне" onClick={onZatvori}>
          ×
        </button>
      </header>

      <form
        id="blog-termin-forma"
        className="nk-tyalo"
        onSubmit={(event) => {
          event.preventDefault();
          zapis.mutate();
        }}
      >
        {otvoren && (
          <>
            <Pole id="bt-ime" label="Име" required error={poPoleta['name']}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  value={stoynosti.name}
                  maxLength={200}
                  onChange={(event) => postavi({ name: event.target.value })}
                />
              )}
            </Pole>

            <Pole
              id="bt-kratko"
              label="Кратко име"
              hint="Празно значи „направи го от името“. Малки латински букви, цифри и тирета."
              error={poPoleta['slug']}
            >
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  value={stoynosti.slug}
                  maxLength={200}
                  onChange={(event) => postavi({ slug: event.target.value })}
                />
              )}
            </Pole>

            {kategoriya && (
              <Pole
                id="bt-roditel"
                label="Родителска категория"
                hint="Главните са плътно вляво, децата — с отстъп. Дървото е до три нива."
                error={poPoleta['parentId']}
              >
                {(rekviziti) => (
                  <select
                    {...rekviziti}
                    className="forma__vhod"
                    value={stoynosti.parentId}
                    onChange={(event) => postavi({ parentId: event.target.value })}
                  >
                    <option value="">— главна категория —</option>
                    {kategorii.data?.map((red) => (
                      <option
                        key={red.id}
                        value={red.id}
                        disabled={zabraneni.has(red.id) || red.depth + 1 >= NAY_DALBOKO}
                      >
                        {'\u00A0'.repeat(red.depth * 3)}
                        {red.name}
                      </option>
                    ))}
                  </select>
                )}
              </Pole>
            )}

            <Pole id="bt-opisanie" label="Описание" error={poPoleta['description']}>
              {(rekviziti) => (
                <textarea
                  {...rekviziti}
                  className="forma__vhod"
                  rows={5}
                  value={stoynosti.description}
                  maxLength={2000}
                  onChange={(event) => postavi({ description: event.target.value })}
                />
              )}
            </Pole>
          </>
        )}
      </form>

      <footer className="nk-kray">
        {problem && (
          <p className="forma__greshka" role="alert">
            {problem}
          </p>
        )}

        <button type="button" className="forma__but forma__but--tih" disabled={zapis.isPending} onClick={onZatvori}>
          Отказ
        </button>

        <button
          type="submit"
          form="blog-termin-forma"
          className="forma__but forma__but--glaven"
          disabled={zapis.isPending}
        >
          {zapis.isPending ? 'Записва…' : nov ? 'Добавяне' : 'Запазване'}
        </button>
      </footer>
    </dialog>
  );
}
