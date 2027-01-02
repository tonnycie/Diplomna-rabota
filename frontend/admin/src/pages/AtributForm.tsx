import { useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import {
  iztriyAtribut,
  iztriyStoynost,
  podrediStoynostite,
  redaktirayAtribut,
  sazdayAtribut,
  vzemiAtribut,
  vzemiGrupi,
  VIDOVE,
  vidSpored,
} from '../api/atributi';
import type { AttributeDetail, AttributeValueItem } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';
import type { FormTab } from '../components/templates/FormPage';
import { StoynostProzorec } from './StoynostProzorec';
import './Atributi.css';
import './TaksonomiyaForma.css';

interface Stoynosti {
  name: string;
  slug: string;
  inputKind: string;
  attributeGroupId: string;
  isVariantAxis: boolean;
  isFilterable: boolean;
  helpText: string;
  unit: string;
  sortOrder: string;
  isActive: boolean;
}

const PRAZEN: Stoynosti = {
  name: '',
  slug: '',
  inputKind: 'Select',
  attributeGroupId: '',
  isVariantAxis: false,
  isFilterable: true,
  helpText: '',
  unit: '',
  sortOrder: '',
  isActive: true,
};

function otZapisa(zapis: AttributeDetail): Stoynosti {
  return {
    name: zapis.name,
    slug: zapis.slug,
    inputKind: zapis.inputKind,
    attributeGroupId: zapis.attributeGroupId ?? '',
    isVariantAxis: zapis.isVariantAxis,
    isFilterable: zapis.isFilterable,
    helpText: zapis.helpText ?? '',
    unit: zapis.unit ?? '',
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

export function AtributForm() {
  const { id } = useParams();
  const navigirai = useNavigate();
  const kesh = useQueryClient();

  const nov = !id;

  const [stoynosti, setStoynosti] = useState<Stoynosti>(PRAZEN);
  const [nachalni, setNachalni] = useState<Stoynosti>(PRAZEN);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('osnovni');
  const [vDialog, setVDialog] = useState<{ otvoren: boolean; id: string | null }>({
    otvoren: false,
    id: null,
  });
  const [zaIztrivane, setZaIztrivane] = useState(false);

  const zapis = useQuery({
    queryKey: ['atribut', id],
    queryFn: () => vzemiAtribut(id ?? ''),
    enabled: !nov,
  });

  const grupi = useQuery({ queryKey: ['atributni-grupi'], queryFn: vzemiGrupi });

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

  /**
   * Смяната на вида влачи и двете зависими полета. Без това формата праща
   * „ос“ върху вид, който не може да е ос, и получава 400 за нещо, което
   * човекът е отметнал преди две минути и вече не вижда.
   */
  function smeniVida(kod: string) {
    const izbran = vidSpored(kod);

    postavi({
      inputKind: kod,
      isVariantAxis: izbran?.os === true && stoynosti.isVariantAxis,
      unit: izbran?.edinica === true ? stoynosti.unit : '',
    });
  }

  const zapazi = useMutation({
    mutationFn: () => {
      const telo = {
        attributeGroupId: prazno(stoynosti.attributeGroupId),
        name: stoynosti.name,
        slug: prazno(stoynosti.slug),
        inputKind: stoynosti.inputKind,
        isVariantAxis: stoynosti.isVariantAxis,
        isFilterable: stoynosti.isFilterable,
        helpText: prazno(stoynosti.helpText),
        unit: prazno(stoynosti.unit),
        isActive: stoynosti.isActive,
      };

      return nov
        ? sazdayAtribut(telo)
        : redaktirayAtribut(id ?? '', { ...telo, sortOrder: chislo(stoynosti.sortOrder) });
    },
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      setNachalni(otZapisa(rezultat));

      await kesh.invalidateQueries({ queryKey: ['atributi'] });

      if (nov) {
        // Новият атрибут отива на своя екран, не в списъка: стойностите се
        // въвеждат веднага след записа и са точно там.
        navigirai(`/atributi/${rezultat.id}`, { replace: true });
      } else {
        await kesh.invalidateQueries({ queryKey: ['atribut', id] });
      }
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Атрибутът го няма — някой го е изтрил междувременно.'));
    },
  });

  const iztrivane = useMutation({
    mutationFn: () => iztriyAtribut(id ?? ''),
    onSuccess: async () => {
      await kesh.invalidateQueries({ queryKey: ['atributi'] });
      navigirai('/atributi');
    },
    onError: (greshka) => {
      setZaIztrivane(false);
      setProblem(opishiGreshka(greshka, 'Атрибутът вече го няма.'));
    },
  });

  const iztrivaneNaStoynost = useMutation({
    mutationFn: (stoynostId: string) => iztriyStoynost(stoynostId),
    onSuccess: async () => {
      setProblem(null);
      await kesh.invalidateQueries({ queryKey: ['atribut', id] });
      await kesh.invalidateQueries({ queryKey: ['atribut-termini', id] });
      await kesh.invalidateQueries({ queryKey: ['atributi'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Стойността вече я няма.')),
  });

  const podredba = useMutation({
    mutationFn: (ids: string[]) => podrediStoynostite(id ?? '', ids),
    onSuccess: async () => {
      setProblem(null);
      await kesh.invalidateQueries({ queryKey: ['atribut', id] });

      // Страницата с термините показва реда на речника — да го види веднага.
      await kesh.invalidateQueries({ queryKey: ['atribut-termini', id] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  if (!nov && zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nov && zapis.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(
          zapis.error,
          'Такъв атрибут няма. Може да е изтрит, докато екранът е бил отворен.',
        )}
      </p>
    );
  }

  const stoynostite: AttributeValueItem[] = zapis.data?.values ?? [];
  const izbranVid = vidSpored(stoynosti.inputKind);
  const nosiRechnik = izbranVid?.rechnik === true;
  const trebvaPomosht = stoynosti.isVariantAxis || stoynosti.isFilterable;

  // Смяна на вида, когато вече има стойности: сървърът отказва с
  // „attribute.has_values“. Казва се предварително — човекът е на крачка да
  // натисне „Запази“ и да изгуби минута в недоумение.
  const stoynostiteStavatIzlishni = !nosiRechnik && stoynostite.length > 0;

  /**
   * Разменя две стойности и праща цялата подредба. Два бутона, не влачене:
   * речникът е пет-шест реда, а всяко действие с влачене иска и вариант с
   * едно натискане (WCAG 2.5.7) — тук просто няма влачене.
   */
  function premesti(nomer: number, posoka: -1 | 1) {
    const novi = [...stoynostite];
    const cel = nomer + posoka;
    const tazi = novi[nomer];
    const drugata = novi[cel];

    if (!tazi || !drugata) {
      return;
    }

    novi[nomer] = drugata;
    novi[cel] = tazi;

    podredba.mutate(novi.map((stoynost) => stoynost.id));
  }

  const greshkiVOsnovni = [
    'name',
    'slug',
    'inputKind',
    'attributeGroupId',
    'isVariantAxis',
    'helpText',
    'unit',
    'sortOrder',
  ].filter((pole) => pole in poPoleta).length;

  const osnovni = (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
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
        hint={
          nov
            ? 'Празно значи „извади го от името“. Този адрес влиза в адресите на филтрите.'
            : 'Влиза в адреса на филтъра на витрината, затова смяната му сменя и запазените връзки.'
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

      <Pole
        id="vid"
        label="Вид на въвеждане"
        required
        hint="Само списъкът и мострата носят речник от стойности."
        error={poPoleta.inputKind}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.inputKind}
            onChange={(event) => smeniVida(event.target.value)}
          >
            {VIDOVE.map((edin) => (
              <option key={edin.kod} value={edin.kod}>
                {edin.etiket}
              </option>
            ))}
          </select>
        )}
      </Pole>

      {stoynostiteStavatIzlishni && (
        <p className="taks-forma__problem" role="alert">
          Атрибутът има {stoynostite.length} стойности, а „{izbranVid?.etiket}“ не носи речник.
          Сървърът ще откаже записа — изтрий първо стойностите или върни стария вид.
        </p>
      )}

      <Pole
        id="grupa"
        label="Група"
        hint="Групите подреждат спецификациите на продуктовата страница: „Писане“, „Размери“."
        error={poPoleta.attributeGroupId}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.attributeGroupId}
            onChange={(event) => postavi({ attributeGroupId: event.target.value })}
          >
            <option value="">— без група —</option>
            {(grupi.data ?? []).map((grupa) => (
              <option key={grupa.id} value={grupa.id}>
                {grupa.name}
              </option>
            ))}
          </select>
        )}
      </Pole>

      <div className="forma__pole">
        <label className="taks-forma__kutiyka">
          <input
            type="checkbox"
            checked={stoynosti.isFilterable}
            onChange={(event) => postavi({ isFilterable: event.target.checked })}
          />
          Филтър — може да се показва в лентата отстрани
        </label>

        <p className="forma__podskazka">
          Отметката е разрешението. Къде точно се показва и в какъв ред се
          избира в екрана на категорията.
        </p>
      </div>

      <Pole
        id="pomosht"
        label="Помощен текст"
        required={trebvaPomosht}
        hint={
          trebvaPomosht
            ? 'Задължителен за филтър: купувачът не знае какво е „EF“, докато някой не му каже.'
            : 'По избор. Показва се до полето на продуктовата страница.'
        }
        error={poPoleta.helpText}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.helpText}
            onChange={(event) => postavi({ helpText: event.target.value })}
            maxLength={400}
          />
        )}
      </Pole>

      {izbranVid?.edinica === true && (
        <Pole
          id="edinica"
          label="Мерна единица"
          hint="Показва се след числото: „мм“, „г“. Само числовите атрибути я приемат."
          error={poPoleta.unit}
        >
          {(rekviziti) => (
            <input
              {...rekviziti}
              className="forma__vhod"
              type="text"
              value={stoynosti.unit}
              onChange={(event) => postavi({ unit: event.target.value })}
              maxLength={20}
            />
          )}
        </Pole>
      )}

      {!nov && (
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
          Активен — вижда се на витрината
        </label>
      </div>

      {!nov && (
        <div className="taks-forma__opasna-zona">
          <h2>Изтриване</h2>
          <p>
            {stoynostite.length > 0
              ? `Заедно с атрибута си отиват и ${stoynostite.length} стойности. Ако просто не бива да се вижда, махни отметката „Активен“.`
              : 'Ако просто не бива да се вижда, махни отметката „Активен“.'}
          </p>

          <button
            type="button"
            className="taks-forma__opasen"
            disabled={iztrivane.isPending}
            onClick={() => setZaIztrivane(true)}
          >
            Изтрий атрибута
          </button>
        </div>
      )}
    </>
  );

  let rechnik: ReactNode;

  if (nov) {
    rechnik = (
      <p className="forma__podskazka">
        Стойностите се въвеждат след записа на атрибута: стойност без атрибут няма смисъл.
      </p>
    );
  } else if (!nosiRechnik) {
    rechnik = (
      <p className="forma__podskazka">
        „{izbranVid?.etiket ?? stoynosti.inputKind}“ не носи речник от стойности — числото и
        текстът се въвеждат на самия продукт. Речник имат списъкът, множественият избор и
        мострата.
      </p>
    );
  } else {
    rechnik = (
      <>
        {stoynostite.length === 0 ? (
          <p className="forma__podskazka">
            Още няма стойности. При перата редът е смисъл, не азбука: EF · F · M · B · BB.
          </p>
        ) : (
          <ul className="taks-forma__spisak">
            {stoynostite.map((stoynost, nomer) => (
              <li key={stoynost.id} className="taks-forma__red">
                {stoynosti.inputKind === 'Swatch' && (
                  <span
                    className="atr-mostra"
                    aria-hidden="true"
                    style={
                      stoynost.swatchHex
                        ? {
                            background: stoynost.swatchHex2
                              ? `linear-gradient(135deg, ${stoynost.swatchHex} 50%, ${stoynost.swatchHex2} 50%)`
                              : stoynost.swatchHex,
                          }
                        : undefined
                    }
                  />
                )}

                {stoynost.shortLabel && (
                  <span className="atr-znak atr-znak--os">{stoynost.shortLabel}</span>
                )}

                <span className="taks-forma__red-ime">{stoynost.name}</span>
                <span className="taks-forma__red-adres">{stoynost.slug}</span>

                {!stoynost.isActive && (
                  <span className="taks-forma__red-adres" style={{ color: 'var(--error)' }}>
                    скрита
                  </span>
                )}

                <span className="taks-forma__red-butoni">
                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === 0 || podredba.isPending}
                    aria-label={`Премести „${stoynost.name}“ по-напред`}
                    onClick={() => premesti(nomer, -1)}
                  >
                    ↑
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === stoynostite.length - 1 || podredba.isPending}
                    aria-label={`Премести „${stoynost.name}“ по-назад`}
                    onClick={() => premesti(nomer, 1)}
                  >
                    ↓
                  </button>

                  <button
                    type="button"
                    className="forma__but"
                    onClick={() => setVDialog({ otvoren: true, id: stoynost.id })}
                  >
                    Промени
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={iztrivaneNaStoynost.isPending}
                    onClick={() => iztrivaneNaStoynost.mutate(stoynost.id)}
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
          onClick={() => setVDialog({ otvoren: true, id: null })}
        >
          Нова стойност
        </button>
      </>
    );
  }

  const tabove: FormTab[] = [
    { id: 'osnovni', label: 'Основни', errors: greshkiVOsnovni, content: osnovni },
    {
      id: 'stoynosti',
      label: `Стойности (${nov ? 0 : stoynostite.length})`,
      content: rechnik,
    },
  ];

  return (
    <>
      <FormPage
        title={nov ? 'Нов атрибут' : stoynosti.name}
        description={
          nov
            ? 'Дебелина на перото, цвят, материал. Стойностите се въвеждат след записа.'
            : [
                izbranVid?.etiket ?? stoynosti.inputKind,
                stoynosti.isFilterable ? 'филтър' : null,
                zapis.data?.groupName ?? null,
              ]
                .filter(Boolean)
                .join(' · ')
        }
        tabs={tabove}
        activeTab={tab}
        onTabChange={setTab}
        dirty={promeneno}
        saving={zapazi.isPending}
        onSave={() => zapazi.mutate()}
        onCancel={() => navigirai('/atributi')}
      />

      <StoynostProzorec
        atributId={id ?? ''}
        stoynostId={vDialog.id}
        mostra={stoynosti.inputKind === 'Swatch'}
        otvoren={vDialog.otvoren}
        nachalna={stoynostite.find((stoynost) => stoynost.id === vDialog.id) ?? null}
        onZatvori={() => setVDialog({ otvoren: false, id: null })}
        // Списъците ги опреснява самият диалог; тук остава само затварянето.
        onZapisana={() => setVDialog({ otvoren: false, id: null })}
      />

      <PotvardiIztrivane
        otvoren={zaIztrivane}
        ime={stoynosti.name}
        brayStoynosti={stoynostite.length}
        raboti={iztrivane.isPending}
        onZatvori={() => setZaIztrivane(false)}
        onPotvardi={() => iztrivane.mutate()}
      />
    </>
  );
}

interface PotvardiIztrivaneProps {
  otvoren: boolean;
  ime: string;
  brayStoynosti: number;
  raboti: boolean;
  onZatvori: () => void;
  onPotvardi: () => void;
}

function PotvardiIztrivane({
  otvoren,
  ime,
  brayStoynosti,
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
      aria-label="Изтриване на атрибут"
    >
      <h2>Изтриване на „{ime}“</h2>

      <p className="forma__podskazka">
        {brayStoynosti > 0
          ? `Заедно с атрибута си отиват и ${brayStoynosti} стойности. Изтриването е окончателно.`
          : 'Изтриването е окончателно.'}
      </p>

      <div className="taks-forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Откажи
        </button>

        <button type="button" className="taks-forma__opasen" disabled={raboti} onClick={onPotvardi}>
          {raboti ? 'Изтрива…' : 'Изтрий'}
        </button>
      </div>
    </dialog>
  );
}
