import { useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';

import { redaktirayStoynost, sazdayStoynost } from '../api/atributi';
import type { AttributeValueItem } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';
import './Atributi.css';
import './TaksonomiyaForma.css';

interface StoynostStoynosti {
  name: string;
  shortLabel: string;
  slug: string;
  swatchHex: string;
  swatchHex2: string;
  swatchMediaAssetId: string | null;
  description: string;
  sortOrder: string;
  isActive: boolean;
}

const PRAZNA_STOYNOST: StoynostStoynosti = {
  name: '',
  shortLabel: '',
  slug: '',
  swatchHex: '',
  swatchHex2: '',
  swatchMediaAssetId: null,
  description: '',
  sortOrder: '',
  isActive: true,
};

/**
 * Данните, с които диалогът се пълни при редакция. Структурно, не по конкретен
 * тип: редакторът в `AtributForm` подава `AttributeValueItem`, страницата с
 * термините — ред от таблицата си, а и двата носят тези полета.
 */
export interface StoynostNachalna {
  name: string;
  shortLabel: string | null;
  slug: string;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  description: string | null;
  sortOrder: number;
  isActive: boolean;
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

interface StoynostProzorecProps {
  atributId: string;
  stoynostId: string | null;
  mostra: boolean;
  otvoren: boolean;

  /** Стойността при редакция; null при нова. Чете се чак при отваряне. */
  nachalna: StoynostNachalna | null;

  onZatvori: () => void;
  onZapisana: (zapis: AttributeValueItem) => void;
}

/**
 * Стойността (терминът) се редактира в диалог, не на свой екран: тя е речник
 * вътре в атрибута. Диалогът е общ за редактора в `AtributForm` и за страница
 * „Конфигуриране на термини“ — същите полета, същите крайни точки.
 *
 * Записът инвалидира и двата списъка (`atribut` и `atribut-termini`), така че
 * промяна на едното място се вижда веднага на другото.
 */
export function StoynostProzorec({
  atributId,
  stoynostId,
  mostra,
  otvoren,
  nachalna,
  onZatvori,
  onZapisana,
}: StoynostProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const kesh = useQueryClient();
  const [stoynosti, setStoynosti] = useState<StoynostStoynosti>(PRAZNA_STOYNOST);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  // Началната се чете през ref, не направо в зависимостите на долния
  // useEffect: всяко опресняване на списъка я сменя и формата би се върнала
  // към записаното, точно докато човекът пише.
  const nachalnaRef = useRef(nachalna);

  nachalnaRef.current = nachalna;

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

  useEffect(() => {
    if (!otvoren) {
      return;
    }

    setPoPoleta({});
    setProblem(null);

    if (stoynostId === null) {
      // Чист лист при всяко отваряне, иначе последната стойност остава в
      // полетата и изглежда, че диалогът предлага да я създаде пак.
      setStoynosti(PRAZNA_STOYNOST);

      return;
    }

    const tazi = nachalnaRef.current;

    if (tazi) {
      setStoynosti({
        name: tazi.name,
        shortLabel: tazi.shortLabel ?? '',
        slug: tazi.slug,
        swatchHex: tazi.swatchHex ?? '',
        swatchHex2: tazi.swatchHex2 ?? '',
        swatchMediaAssetId: tazi.swatchMediaAssetId,
        description: tazi.description ?? '',
        sortOrder: String(tazi.sortOrder),
        isActive: tazi.isActive,
      });
    }
  }, [otvoren, stoynostId]);

  function postavi(promyana: Partial<StoynostStoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));
  }

  const zapazi = useMutation({
    mutationFn: () => {
      const telo = {
        name: stoynosti.name,
        shortLabel: prazno(stoynosti.shortLabel),
        slug: prazno(stoynosti.slug),
        swatchHex: prazno(stoynosti.swatchHex),
        swatchHex2: prazno(stoynosti.swatchHex2),
        swatchMediaAssetId: stoynosti.swatchMediaAssetId,
        description: prazno(stoynosti.description),
        isActive: stoynosti.isActive,
      };

      return stoynostId === null
        ? sazdayStoynost(atributId, telo)
        : redaktirayStoynost(stoynostId, { ...telo, sortOrder: chislo(stoynosti.sortOrder) });
    },
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});

      // И двете места наведнъж: редакторът на атрибута и страницата с
      // термините четат едни данни през различни ключове.
      await kesh.invalidateQueries({ queryKey: ['atribut', atributId] });
      await kesh.invalidateQueries({ queryKey: ['atribut-termini', atributId] });
      await kesh.invalidateQueries({ queryKey: ['atributi'] });

      onZapisana(rezultat);
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Стойността я няма — някой я е изтрил междувременно.'));
    },
  });

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label={stoynostId === null ? 'Нова стойност' : 'Промяна на стойност'}
    >
      <h2>{stoynostId === null ? 'Нова стойност' : stoynosti.name || 'Стойност'}</h2>

      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <Pole id="stoynost-ime" label="Име" required error={poPoleta.name}>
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
        id="stoynost-kratko"
        label="Кратък етикет"
        hint="Онова, което се изписва върху бутона: „F“. Пълното име остава в етикета — „F — средно-тънко“."
        error={poPoleta.shortLabel}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.shortLabel}
            onChange={(event) => postavi({ shortLabel: event.target.value })}
            maxLength={20}
          />
        )}
      </Pole>

      <Pole
        id="stoynost-slug"
        label="Адрес"
        hint="Уникален в рамките на атрибута: „черен“ може да е и в друг атрибут."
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

      {mostra && (
        <>
          <div className="forma__pole">
            <span className="forma__etiket">Мостра</span>

            <div className="atr-mostra-red">
              <span
                className="atr-mostra atr-mostra--golyama"
                aria-hidden="true"
                style={
                  stoynosti.swatchHex
                    ? {
                        background: stoynosti.swatchHex2
                          ? `linear-gradient(135deg, ${stoynosti.swatchHex} 50%, ${stoynosti.swatchHex2} 50%)`
                          : stoynosti.swatchHex,
                      }
                    : undefined
                }
              />

              <input
                className="forma__vhod"
                type="text"
                value={stoynosti.swatchHex}
                aria-label="Основен цвят"
                placeholder="#17181A"
                maxLength={7}
                onChange={(event) => postavi({ swatchHex: event.target.value })}
              />

              <input
                className="forma__vhod"
                type="text"
                value={stoynosti.swatchHex2}
                aria-label="Втори цвят"
                placeholder="#C3A049"
                maxLength={7}
                onChange={(event) => postavi({ swatchHex2: event.target.value })}
              />
            </div>

            <p className="forma__podskazka">
              Шест знака след решетка: #17181A. Вторият цвят е за двуцветните —
              лак и обков. Сам, без първия, не се приема.
            </p>

            {poPoleta.swatchHex && <p className="forma__greshka">{poPoleta.swatchHex}</p>}

            {poPoleta.swatchHex2 && <p className="forma__greshka">{poPoleta.swatchHex2}</p>}
          </div>

          <PoleSnimka
            label="Снимка на мострата"
            izbrano={stoynosti.swatchMediaAssetId}
            hint="За покрития, които цвят не описва: карбон, дърво, гравиран метал."
            error={poPoleta.swatchMediaAssetId}
            onSmyana={(izbrano) => postavi({ swatchMediaAssetId: izbrano })}
          />
        </>
      )}

      <Pole
        id="stoynost-opisanie"
        label="Описание"
        hint="По избор. Пази се отсега; витрината още не го показва — SEO употребата му предстои."
        error={poPoleta.description}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.description}
            onChange={(event) => postavi({ description: event.target.value })}
            maxLength={1000}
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
