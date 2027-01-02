import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  sazdayKategoriya,
  splesni,
  TAVAN_NA_DALBOCHINATA,
  vzemiDarvoto,
} from '../api/kategorii';
import type { CategoryDetail } from '../api/kategorii';
import { Pole } from '../components/Pole';
import {
  BanerPole,
  ChzvRedaktor,
  DolnoOpisaniePole,
  FlagovePoleta,
  ImeIAdresPoleta,
  kamTyalo,
  OpisaniePole,
  PlochkaPole,
  PodredbaPoPodrazbiranePole,
  PRAZNI_STOYNOSTI,
  SeoPoleta,
} from './KategoriyaPoleta';
import type { KategoriyaStoynosti } from './KategoriyaPoleta';

// Черупката е на прозореца за файлове, полетата са общите на формите.
import '../components/templates/FormPage.css';
import '../components/ProzorecZaFaylove.css';
import './TaksonomiyaForma.css';
import './NovaKategoriyaProzorec.css';

interface NovaKategoriyaProzorecProps {
  otvoren: boolean;
  onZatvori: () => void;

  /** След успешен запис: екранът отдолу затваря и казва какво е станало. */
  onSazdadena: (zapis: CategoryDetail) => void;
}

/**
 * Поп-ъпът „Добавяне на нова категория“ — всички полета на категорията на
 * едно място, по реда на собственика. Пълната форма (`/kategorii/{id}`)
 * остава за редакция; двете делят полетата от `KategoriyaPoleta`.
 */
export function NovaKategoriyaProzorec({
  otvoren,
  onZatvori,
  onSazdadena,
}: NovaKategoriyaProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kesh = useQueryClient();

  const [stoynosti, setStoynosti] = useState<KategoriyaStoynosti>(PRAZNI_STOYNOSTI);
  const [roditel, setRoditel] = useState('');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      // Всяко отваряне започва начисто: прозорецът е за НОВА категория, а
      // останки от предишната са готова грешка по невнимание.
      setStoynosti(PRAZNI_STOYNOSTI);
      setRoditel('');
      setPoPoleta({});
      setProblem(null);
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  // Цялото дърво за падащото меню на родителя — чете се чак при отваряне.
  const darvo = useQuery({
    queryKey: ['kategorii'],
    queryFn: vzemiDarvoto,
    enabled: otvoren,
  });

  const redove = splesni(darvo.data ?? []);

  function postavi(promyana: Partial<KategoriyaStoynosti>) {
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

  const zapis = useMutation({
    mutationFn: () =>
      sazdayKategoriya({
        ...kamTyalo(stoynosti),
        parentId: roditel === '' ? null : roditel,
      }),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});

      // Префиксът хваща таблицата, дървото на „Подредба“ и това меню.
      await kesh.invalidateQueries({ queryKey: ['kategorii'] });

      onSazdadena(rezultat);
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka));
    },
  });

  return (
    <dialog
      ref={dialogRef}
      className="pz-faylove nk-prozorec"
      aria-label="Добавяне на нова категория"
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">Добавяне на нова категория</h2>

        <button
          type="button"
          className="pz-faylove__zatvori"
          aria-label="Затваряне"
          onClick={onZatvori}
        >
          ×
        </button>
      </header>

      <div className="nk-tyalo">
        {/* Полетата живеят, докато прозорецът е отворен: отварянето почва
            начисто (виж ефекта горе), а не затварянето — така случаен Esc
            не изтрива написаното, докато диалогът още се вижда. */}
        {otvoren && (
          <>
            <ImeIAdresPoleta
              stoynosti={stoynosti}
              poPoleta={poPoleta}
              onPromyana={postavi}
              nova
            />

            <Pole
              id="nk-roditel"
              label="Родителска категория"
              hint="Главните са плътно вляво, децата — с отстъп. Новата влиза най-отзад между братята си; редът после се нагласява в „Подредба“."
              error={poPoleta.parentId}
            >
              {(rekviziti) => (
                <select
                  {...rekviziti}
                  className="forma__vhod"
                  value={roditel}
                  onChange={(event) => setRoditel(event.target.value)}
                >
                  <option value="">— главна категория —</option>

                  {redove.map((red) => (
                    <option
                      key={red.vazel.id}
                      value={red.vazel.id}
                      // Под възел на тавана не може да има деца: по-добре
                      // неизбираема опция, отколкото отказ след „Добавяне“.
                      disabled={red.vazel.depth + 1 >= TAVAN_NA_DALBOCHINATA}
                    >
                      {'\u00A0'.repeat(red.vazel.depth * 3)}
                      {red.vazel.name}
                    </option>
                  ))}
                </select>
              )}
            </Pole>

            <OpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <PlochkaPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <BanerPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <DolnoOpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <ChzvRedaktor stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <SeoPoleta stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <FlagovePoleta stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <PodredbaPoPodrazbiranePole
              stoynosti={stoynosti}
              poPoleta={poPoleta}
              onPromyana={postavi}
            />
          </>
        )}
      </div>

      <footer className="nk-kray">
        {problem && (
          <p className="forma__greshka" role="alert">
            {problem}
          </p>
        )}

        <button
          type="button"
          className="forma__but forma__but--tih"
          disabled={zapis.isPending}
          onClick={onZatvori}
        >
          Отказ
        </button>

        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={zapis.isPending}
          onClick={() => zapis.mutate()}
        >
          {zapis.isPending ? 'Добавя…' : 'Добавяне на нова категория'}
        </button>
      </footer>
    </dialog>
  );
}
