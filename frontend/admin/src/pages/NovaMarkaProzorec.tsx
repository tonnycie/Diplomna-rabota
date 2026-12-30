import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { sazdayMarka, vzemiMarkiZaIzbor } from '../api/marki';
import type { BrandDetail } from '../api/marki';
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
  PRAZNI_STOYNOSTI,
  SeoPoleta,
} from './MarkaPoleta';
import type { MarkaStoynosti } from './MarkaPoleta';

// Черупката е на прозореца за файлове, размерите — на категорийния поп-ъп
// (класовете nk-* са общи за двата), полетата са общите на формите.
import '../components/templates/FormPage.css';
import '../components/ProzorecZaFaylove.css';
import './TaksonomiyaForma.css';
import './NovaKategoriyaProzorec.css';

interface NovaMarkaProzorecProps {
  otvoren: boolean;
  onZatvori: () => void;

  /** След успешен запис: екранът отдолу затваря и казва какво е станало. */
  onSazdadena: (zapis: BrandDetail) => void;
}

/**
 * Поп-ъпът „Добавяне на нова търговска марка“ — всички полета на марката на
 * едно място, по реда на собственика. Пълната форма (`/marki/{id}`) остава
 * за редакция (тя носи и сериите); двете делят полетата от `MarkaPoleta`.
 */
export function NovaMarkaProzorec({
  otvoren,
  onZatvori,
  onSazdadena,
}: NovaMarkaProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kesh = useQueryClient();

  const [stoynosti, setStoynosti] = useState<MarkaStoynosti>(PRAZNI_STOYNOSTI);
  const [roditel, setRoditel] = useState('');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      // Всяко отваряне започва начисто: прозорецът е за НОВА марка, а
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

  // Целият списък за падащото „Главна марка“ — чете се чак при отваряне.
  const marki = useQuery({
    queryKey: ['marki', 'za-izbor'],
    queryFn: vzemiMarkiZaIzbor,
    enabled: otvoren,
  });

  function postavi(promyana: Partial<MarkaStoynosti>) {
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
      sazdayMarka({
        ...kamTyalo(stoynosti),
        parentId: roditel === '' ? null : roditel,
      }),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});

      // Префиксът хваща таблицата и падащите списъци с марки.
      await kesh.invalidateQueries({ queryKey: ['marki'] });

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
      aria-label="Добавяне на нова търговска марка"
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">Добавяне на нова търговска марка</h2>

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

            <GlavnaMarkaPole
              redove={marki.data ?? []}
              stoynost={roditel}
              poPoleta={poPoleta}
              onPromyana={setRoditel}
            />

            <OpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <LogoPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <BanerPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <DolnoOpisaniePole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <ChzvRedaktor stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <SeoPoleta stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
            <AktivnaPole stoynosti={stoynosti} poPoleta={poPoleta} onPromyana={postavi} />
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
          {zapis.isPending ? 'Добавя…' : 'Добавяне на нова търговска марка'}
        </button>
      </footer>
    </dialog>
  );
}
