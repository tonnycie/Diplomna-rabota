import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  redaktirayKategoriya,
  sazdayKategoriya,
  vzemiKategoriya,
} from '../api/kategorii';
import { kamKategoriya } from '../vitrina';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import { KategoriyaFiltri } from './KategoriyaFiltri';
import {
  BanerPole,
  ChzvRedaktor,
  DolnoOpisaniePole,
  FlagovePoleta,
  ImeIAdresPoleta,
  kamTyalo,
  OpisaniePole,
  otZapisa,
  PlochkaPole,
  PodredbaPoPodrazbiranePole,
  PRAZNI_STOYNOSTI,
  SeoPoleta,
} from './KategoriyaPoleta';
import type { KategoriyaStoynosti } from './KategoriyaPoleta';
import './TaksonomiyaForma.css';

// Стойностите, преводът от записа и тялото за записване са общи с поп-ъпа
// „Добавяне на нова категория“ (`KategoriyaPoleta`): формата носи и новите
// полета (долно описание, ЧЗВ, банер, подредба), за да не ги изтрие PUT,
// който изпраща всичко.
type Stoynosti = KategoriyaStoynosti;

const PRAZNA: Stoynosti = PRAZNI_STOYNOSTI;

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
      const telo = kamTyalo(stoynosti);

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
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nova && zapis.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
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

  const greshkiVOsnovni = [
    'name',
    'slug',
    'description',
    'imageMediaAssetId',
    'bannerMediaAssetId',
    'defaultSort',
  ].filter((pole) => pole in poPoleta).length;

  // Грешките по ЧЗВ редовете идват с ключове faqs[0].Question — броят се по
  // представката, за да светне табът, където и да е сбърканият ред.
  const greshkiVSadarzhanie = ['bottomDescription', 'faqTitle']
    .filter((pole) => pole in poPoleta).length
    + Object.keys(poPoleta).filter((pole) => pole.startsWith('faqs')).length;

  const greshkiVSeo = ['metaTitle', 'metaDescription']
    .filter((pole) => pole in poPoleta).length;

  // Полетата са общите с поп-ъпа „Добавяне на нова категория“
  // (`KategoriyaPoleta`) — двете места не бива да се разминат.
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

      <OpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      {/* Банерът е до плочката: двете снимки на категорията са едно до друго. */}
      <PlochkaPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
      <BanerPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      <FlagovePoleta stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />

      <PodredbaPoPodrazbiranePole
        stoynosti={stoynosti}
        poPoleta={poPoleta}
        onPromyana={postavi}
      />
    </>
  );

  // Долното описание и ЧЗВ са в свой таб: двете са дълго съдържание и в
  // „Основни“ биха избутали флаговете и снимките извън екрана.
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
        Адресът на витрината ще е <code>/kategoriya/{stoynosti.slug || '…'}</code>
        {!nova && stoynosti.slug !== '' && (
          <>
            {' · '}
            <a href={kamKategoriya(stoynosti.slug)} target="_blank" rel="noreferrer">
              Виж в магазина
            </a>
          </>
        )}
      </p>
    </>
  );

  const tabove: FormTab[] = [
    { id: 'osnovni', label: 'Основни', errors: greshkiVOsnovni, content: osnovni },
    { id: 'sadarzhanie', label: 'Съдържание', errors: greshkiVSadarzhanie, content: sadarzhanie },
    { id: 'seo', label: 'SEO', errors: greshkiVSeo, content: seo },
  ];

  // Филтрите искат ид: връзката се пише върху самата категория. Затова табът
  // идва след първия запис — както галерията и вариантите на продукт.
  //
  // Табът се пише веднага при всяко действие, а не с бутона „Запази“ долу:
  // това е и причината да е отделен компонент. Тук влезе в Етап 5, защото в
  // Етап 4 остана написан и невключен — крайната точка и екранът бяха готови,
  // но панелът нямаше откъде да ги стигне.
  if (!nova && id) {
    tabove.push({
      id: 'filtri',
      label: 'Филтри',
      content: <KategoriyaFiltri kategoriyaId={id} />,
    });
  }

  return (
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
  );
}
