import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  redaktirayKategoriya,
  sazdayKategoriya,
  vzemiKategoriya,
} from '../api/kategorii';
import type { CategoryCreate, CategoryDetail } from '../api/kategorii';
import { vzemiFayl } from '../api/media';
import { IzborNaSnimka } from '../components/IzborNaSnimka';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import './KategoriyaForm.css';

interface Stoynosti {
  name: string;
  slug: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  imageMediaAssetId: string | null;
  isActive: boolean;
  showInMenu: boolean;
}

const PRAZNA: Stoynosti = {
  name: '',
  slug: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  imageMediaAssetId: null,
  isActive: true,
  showInMenu: true,
};

function otZapisa(zapis: CategoryDetail): Stoynosti {
  return {
    name: zapis.name,
    slug: zapis.slug,
    description: zapis.description ?? '',
    metaTitle: zapis.metaTitle ?? '',
    metaDescription: zapis.metaDescription ?? '',
    imageMediaAssetId: zapis.imageMediaAssetId,
    isActive: zapis.isActive,
    showInMenu: zapis.showInMenu,
  };
}

/** Празното поле значи „няма стойност“, не низ от нула знака. */
function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

export function KategoriyaForm() {
  const { id } = useParams();
  const [adresni] = useSearchParams();
  const navigirai = useNavigate();
  const kesh = useQueryClient();

  const nova = !id;
  const roditelOtAdresa = adresni.get('parent');

  const [stoynosti, setStoynosti] = useState<Stoynosti>(PRAZNA);
  const [nachalni, setNachalni] = useState<Stoynosti>(PRAZNA);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('osnovni');
  const [izborOtvoren, setIzborOtvoren] = useState(false);

  const zapis = useQuery({
    queryKey: ['kategoriya', id],
    queryFn: () => vzemiKategoriya(id ?? ''),
    enabled: !nova,
  });

  const roditel = useQuery({
    queryKey: ['kategoriya', roditelOtAdresa],
    queryFn: () => vzemiKategoriya(roditelOtAdresa ?? ''),
    enabled: nova && roditelOtAdresa !== null,
  });

  // Снимката се чете отделно: категорията носи само ид-то ѝ, за да не
  // повлече цялата медия при всяко четене на дървото.
  const snimka = useQuery({
    queryKey: ['mediya', stoynosti.imageMediaAssetId],
    queryFn: () => vzemiFayl(stoynosti.imageMediaAssetId ?? ''),
    enabled: stoynosti.imageMediaAssetId !== null,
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

    // Грешката по полето пада при първото пипане: оставена на екрана, тя
    // твърди нещо за текст, който вече не е там.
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
      const telo: Omit<CategoryCreate, 'parentId'> = {
        name: stoynosti.name,
        slug: prazno(stoynosti.slug),
        description: prazno(stoynosti.description),
        metaTitle: prazno(stoynosti.metaTitle),
        metaDescription: prazno(stoynosti.metaDescription),
        imageMediaAssetId: stoynosti.imageMediaAssetId,
        isActive: stoynosti.isActive,
        showInMenu: stoynosti.showInMenu,
      };

      return nova
        ? sazdayKategoriya({ ...telo, parentId: roditelOtAdresa })
        : redaktirayKategoriya(id ?? '', telo);
    },
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      setNachalni(otZapisa(rezultat));

      await kesh.invalidateQueries({ queryKey: ['kategorii'] });

      // Новата категория отива в дървото: там се вижда къде е влязла и
      // оттам се подрежда. Промяната остава на екрана си.
      if (nova) {
        navigirai('/kategorii');
      } else {
        await kesh.invalidateQueries({ queryKey: ['kategoriya', id] });
      }
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Категорията я няма — някой я е изтрил междувременно.'));
    },
  });

  if (!nova && zapis.isPending) {
    return <p className="kategoriya-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nova && zapis.error) {
    return (
      <p className="kategoriya-forma__sastoyanie kategoriya-forma__sastoyanie--greshka">
        {opishiGreshka(zapis.error, 'Такава категория няма. Може да е изтрита, докато екранът е бил отворен.')}
      </p>
    );
  }

  const trohi = zapis.data?.breadcrumbs ?? [];

  const zaglavie = nova
    ? (roditel.data ? `Нова подкатегория в „${roditel.data.name}“` : 'Нова главна категория')
    : stoynosti.name;

  const opisanie = nova
    ? 'Адресът излиза от името по Закона за транслитерацията, ако не е написан ръчно.'
    : trohi.map((troha) => troha.name).join(' → ');

  const greshkiVOsnovni = ['name', 'slug', 'description', 'imageMediaAssetId']
    .filter((pole) => pole in poPoleta).length;

  const greshkiVSeo = ['metaTitle', 'metaDescription']
    .filter((pole) => pole in poPoleta).length;

  const osnovni = (
    <>
      {problem && (
        <p className="kategoriya-forma__problem" role="alert">
          {problem}
        </p>
      )}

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
        hint={nova
          ? 'Празно значи „извади го от името“: „Писалки с перо“ става pisalki-s-pero.'
          : 'Смяната записва пренасочване 301 от стария адрес — старите връзки не се чупят.'}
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
            placeholder={nova ? 'по избор' : undefined}
          />
        )}
      </Pole>

      <Pole
        id="opisanie"
        label="Текст над решетката"
        hint="Показва се на категорийната страница. На мобилно влиза в акордеон, но стои в HTML-а."
        error={poPoleta.description}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={5}
            value={stoynosti.description}
            onChange={(event) => postavi({ description: event.target.value })}
            maxLength={8000}
          />
        )}
      </Pole>

      <div className="forma__pole">
        <span className="forma__etiket">Снимка</span>

        <div className="kategoriya-forma__snimka">
          {stoynosti.imageMediaAssetId && snimka.data ? (
            <img
              className="kategoriya-forma__preglet"
              src={snimka.data.url}
              alt={snimka.data.altText ?? snimka.data.originalFileName}
            />
          ) : (
            <span className="kategoriya-forma__bez-snimka">Няма избрана снимка</span>
          )}

          <div className="kategoriya-forma__snimka-butoni">
            <button
              type="button"
              className="forma__but"
              onClick={() => setIzborOtvoren(true)}
            >
              {stoynosti.imageMediaAssetId ? 'Смени снимката' : 'Избери снимка'}
            </button>

            {stoynosti.imageMediaAssetId && (
              <button
                type="button"
                className="forma__but forma__but--tih"
                onClick={() => postavi({ imageMediaAssetId: null })}
              >
                Махни
              </button>
            )}
          </div>
        </div>

        {poPoleta.imageMediaAssetId && (
          <p className="forma__greshka">{poPoleta.imageMediaAssetId}</p>
        )}
      </div>

      <div className="forma__pole">
        <label className="kategoriya-forma__kutiyka">
          <input
            type="checkbox"
            checked={stoynosti.isActive}
            onChange={(event) => postavi({ isActive: event.target.checked })}
          />
          Активна — вижда се на витрината
        </label>

        <label className="kategoriya-forma__kutiyka">
          <input
            type="checkbox"
            checked={stoynosti.showInMenu}
            onChange={(event) => postavi({ showInMenu: event.target.checked })}
          />
          В менюто
        </label>

        <p className="forma__podskazka">
          Двата флага са отделни: категория може да е достъпна по адрес и да я няма в
          менюто — например сезонна. Менюто и блокът с подкатегории в страницата четат
          един и същи флаг.
        </p>
      </div>
    </>
  );

  const seo = (
    <>
      <Pole
        id="meta-zaglavie"
        label="SEO заглавие"
        hint="Празно значи, че заглавието се прави от името на категорията."
        error={poPoleta.metaTitle}
      >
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
        hint="До 400 знака. Търсачката показва първите около 160."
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
        Адресът на витрината ще е <code>/kategoriya/{stoynosti.slug || '…'}</code>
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
        title={zaglavie}
        description={opisanie}
        tabs={tabove}
        activeTab={tab}
        onTabChange={setTab}
        dirty={promeneno}
        saving={zapazi.isPending}
        onSave={() => zapazi.mutate()}
        onCancel={() => navigirai('/kategorii')}
      />

      <IzborNaSnimka
        otvoren={izborOtvoren}
        izbrano={stoynosti.imageMediaAssetId}
        onIzbor={(izbrano) => postavi({ imageMediaAssetId: izbrano })}
        onZatvori={() => setIzborOtvoren(false)}
      />
    </>
  );
}
