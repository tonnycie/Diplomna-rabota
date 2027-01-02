import { useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';

import { sazdayAtribut, VIDOVE } from '../api/atributi';
import type { AttributeDetail } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { Pole } from '../components/Pole';

// Черупката е на прозореца за файлове, полетата са общите на формите.
import '../components/templates/FormPage.css';
import '../components/ProzorecZaFaylove.css';
import './TaksonomiyaForma.css';
import './NovAtributProzorec.css';

interface NovAtributProzorecProps {
  otvoren: boolean;
  onZatvori: () => void;

  /** След успешен запис: екранът отдолу затваря и сочи към редакцията. */
  onSazdaden: (zapis: AttributeDetail) => void;
}

/**
 * Поп-ъпът „Добавяне на атрибут“ — трите полета, с които атрибутът се ражда:
 * име, кратко име и вид. Всичко останало (група, роля, помощен текст,
 * стойностите) се настройва после в пълната редакция — успешното съобщение
 * води право там. Подразбирането е най-тихото: без група, не е ос, не е
 * филтър, активен.
 */
export function NovAtributProzorec({ otvoren, onZatvori, onSazdaden }: NovAtributProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kesh = useQueryClient();

  const [ime, setIme] = useState('');
  const [slug, setSlug] = useState('');
  const [vid, setVid] = useState('Select');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      // Всяко отваряне започва начисто: прозорецът е за НОВ атрибут, а
      // останки от предишния са готова грешка по невнимание.
      setIme('');
      setSlug('');
      setVid('Select');
      setPoPoleta({});
      setProblem(null);
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  function pochisti(pole: string) {
    setPoPoleta((predishni) => {
      if (!(pole in predishni)) {
        return predishni;
      }

      const novi = { ...predishni };

      delete novi[pole];

      return novi;
    });
  }

  const zapis = useMutation({
    mutationFn: () =>
      sazdayAtribut({
        attributeGroupId: null,
        name: ime,
        slug: slug.trim() === '' ? null : slug.trim(),
        inputKind: vid,
        isVariantAxis: false,
        isFilterable: false,
        helpText: null,
        unit: null,
        isActive: true,
      }),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});

      await kesh.invalidateQueries({ queryKey: ['atributi'] });

      onSazdaden(rezultat);
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka));
    },
  });

  return (
    <dialog
      ref={dialogRef}
      className="pz-faylove na-prozorec"
      aria-label="Добавяне на атрибут"
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">Добавяне на атрибут</h2>

        <button
          type="button"
          className="pz-faylove__zatvori"
          aria-label="Затваряне"
          onClick={onZatvori}
        >
          ×
        </button>
      </header>

      <div className="na-tyalo">
        {otvoren && (
          <>
            <Pole id="na-ime" label="Име на атрибута" required error={poPoleta.name}>
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="text"
                  value={ime}
                  onChange={(event) => {
                    setIme(event.target.value);
                    pochisti('name');
                  }}
                  maxLength={200}
                />
              )}
            </Pole>

            <Pole
              id="na-slug"
              label="Кратко име"
              hint="Латиница с тирета. Празно значи „извади го от името“. Става параметър във филтъра на витрината — смяната му по-късно чупи запазени и споделени връзки."
              error={poPoleta.slug}
            >
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="text"
                  value={slug}
                  onChange={(event) => {
                    setSlug(event.target.value);
                    pochisti('slug');
                  }}
                  maxLength={200}
                  placeholder="по избор"
                />
              )}
            </Pole>

            <Pole
              id="na-vid"
              label="Вид на въвеждане"
              required
              hint="Само списъкът и мострата носят речник от стойности."
              error={poPoleta.inputKind}
            >
              {(rekviziti) => (
                <select
                  {...rekviziti}
                  className="forma__vhod"
                  value={vid}
                  onChange={(event) => {
                    setVid(event.target.value);
                    pochisti('inputKind');
                  }}
                >
                  {VIDOVE.map((edin) => (
                    <option key={edin.kod} value={edin.kod}>
                      {edin.etiket}
                    </option>
                  ))}
                </select>
              )}
            </Pole>
          </>
        )}
      </div>

      <footer className="na-kray">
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
          {zapis.isPending ? 'Добавя…' : 'Добавяне на атрибут'}
        </button>
      </footer>
    </dialog>
  );
}
