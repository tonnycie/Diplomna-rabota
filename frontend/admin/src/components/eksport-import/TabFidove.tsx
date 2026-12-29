import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaPalno } from '../../api/audit';
import {
  FORMATI_FIDOVE,
  generirayFid,
  imeNaInterval,
  imeNaVidFid,
  INTERVALI,
  iztriyFid,
  novKlyuch,
  POLJA_NA_FIDA,
  redaktirayFid,
  sazdayFid,
  VIDOVE_FIDOVE,
  vzemiFidove,
} from '../../api/fidove';
import type { Fid, FidZaZapis } from '../../api/fidove';
import { opishiGreshka } from '../../api/greshki';
import { splesni, vzemiDarvoto } from '../../api/kategorii';
import { KopiraneNaVrazkata } from '../KopiraneNaVrazkata';
import { Vapros } from '../Vapros';

interface TabFidoveProps {
  vidim: boolean;
}

interface Forma {
  id: string | null;
  kind: string;
  name: string;
  format: string;
  intervalMinutes: number;
  kategoriya: string;
  includeOutOfStock: boolean;
  polja: string[];
  isActive: boolean;
}

const NOVA_FORMA: Forma = {
  id: null,
  kind: 'Google',
  name: '',
  format: 'Xml',
  intervalMinutes: 1440,
  kategoriya: '',
  includeOutOfStock: true,
  polja: POLJA_NA_FIDA.map((pole) => pole.kod),
  isActive: true,
};

/**
 * Табът „Динамични фидове“: списъкът с адресите за копиране и статистиката,
 * плюс създаване, редакция, спиране, нов ключ и „Генерирай сега“
 * (`09-ui-prozorec.md`). Сървърът връща и препоръчания интервал (решение 3).
 */
export function TabFidove({ vidim }: TabFidoveProps) {
  const queryClient = useQueryClient();

  const [forma, setForma] = useState<Forma | null>(null);
  const [zaIztrivane, setZaIztrivane] = useState<Fid | null>(null);
  const [zaNovKlyuch, setZaNovKlyuch] = useState<Fid | null>(null);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const fidove = useQuery({
    queryKey: ['fidove'],
    queryFn: vzemiFidove,
    enabled: vidim,
  });

  const darvo = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    enabled: vidim && forma !== null,
  });

  const kategorii = useMemo(() => (darvo.data ? splesni(darvo.data) : []), [darvo.data]);

  function osvezhi() {
    void queryClient.invalidateQueries({ queryKey: ['fidove'] });
  }

  function kamTeloto(danni: Forma): FidZaZapis {
    return {
      kind: danni.kind,
      name: danni.name.trim(),
      format: danni.format,
      intervalMinutes: danni.intervalMinutes,
      columns: danni.polja,
      filters: {
        categoryIds: danni.kategoriya ? [danni.kategoriya] : null,
        includeOutOfStock: danni.includeOutOfStock,
      },
      isActive: danni.isActive,
    };
  }

  const zapis = useMutation({
    mutationFn: (danni: Forma) =>
      danni.id ? redaktirayFid(danni.id, kamTeloto(danni)) : sazdayFid(kamTeloto(danni)),
    onSuccess: (zapisan) => {
      osvezhi();
      setForma(null);
      setProblem(null);
      setSaobshtenie(
        zapisan.intervalWarning
          ? `Фидът „${zapisan.name}“ е запазен. ${zapisan.intervalWarning}`
          : `Фидът „${zapisan.name}“ е запазен.`,
      );
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const generirane = useMutation({
    mutationFn: (id: string) => generirayFid(id),
    onSuccess: (rezultat) => {
      osvezhi();
      setProblem(null);
      setSaobshtenie(
        `Фидът е генериран: ${rezultat.products} реда, пропуснати ${rezultat.skipped}.`,
      );
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const spirane = useMutation({
    mutationFn: (fid: Fid) =>
      redaktirayFid(fid.id, {
        kind: fid.kind,
        name: fid.name,
        format: fid.format,
        intervalMinutes: fid.intervalMinutes,
        columns: fid.columns,
        filters: fid.filters,
        isActive: !fid.isActive,
      }),
    onSuccess: (zapisan) => {
      osvezhi();
      setSaobshtenie(zapisan.isActive ? 'Фидът е пуснат.' : 'Фидът е спрян: адресът му вече е 404.');
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const klyuch = useMutation({
    mutationFn: (id: string) => novKlyuch(id),
    onSuccess: () => {
      osvezhi();
      setZaNovKlyuch(null);
      setSaobshtenie('Ключът е сменен: старият адрес вече е 404. Копирай новия.');
    },
    onError: (greshka) => {
      setZaNovKlyuch(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyFid(id),
    onSuccess: () => {
      osvezhi();
      setZaIztrivane(null);
      setSaobshtenie('Фидът е изтрит, заедно с лога на тегленията му.');
    },
    onError: (greshka) => {
      setZaIztrivane(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  function redaktiray(fid: Fid) {
    setForma({
      id: fid.id,
      kind: fid.kind,
      name: fid.name,
      format: fid.format,
      intervalMinutes: fid.intervalMinutes,
      kategoriya: fid.filters.categoryIds?.[0] ?? '',
      includeOutOfStock: fid.filters.includeOutOfStock ?? true,
      polja: fid.columns,
      isActive: fid.isActive,
    });
  }

  return (
    <div className="ei-fidove">
      {problem && <p className="forma__greshka">{problem}</p>}
      {saobshtenie && <p className="ei-uspeh">{saobshtenie}</p>}

      {!forma && (
        <>
          <div className="ei-fidove__glava">
            <h3>Динамични фидове</h3>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              onClick={() => setForma(NOVA_FORMA)}
            >
              Нов фид
            </button>
          </div>

          {fidove.data?.length === 0 && (
            <p className="forma__opisanie">
              Още няма фидове. Фидът е адрес, който Google, Meta или TikTok теглят по
              график — създай един и копирай адреса му в платформата.
            </p>
          )}

          {(fidove.data ?? []).map((fid) => (
            <div key={fid.id} className="ei-fid">
              <div className="ei-fid__red">
                <strong>{fid.name}</strong>
                <span>{imeNaVidFid(fid.kind)}</span>
                <span>{fid.format.toUpperCase()}</span>
                <span>{imeNaInterval(fid.intervalMinutes)}</span>
                <span className={fid.isActive ? 'ei-fid__aktiven' : 'ei-fid__spryan'}>
                  {fid.isActive ? 'активен' : 'спрян'}
                </span>
              </div>

              <div className="ei-fid__adres">
                <code className="ei-fid__url" title={fid.url}>
                  {fid.url}
                </code>
                <KopiraneNaVrazkata
                  adres={fid.url}
                  nadpis="Копиране на адреса"
                  etiket={`Копиране на адреса на „${fid.name}“`}
                  saobshtenie="Адресът е копиран."
                  onUspeh={() => setSaobshtenie('Адресът е копиран.')}
                  onOtkaz={() => setProblem('Копирането не стана — копирай адреса на ръка.')}
                />
              </div>

              <div className="ei-fid__statistika">
                <span>Последно генериране: {kogaPalno(fid.lastGeneratedAt)}</span>
                <span>Редове: {fid.lastProductCount}</span>
                <span>Пропуснати: {fid.lastSkippedCount}</span>
                <span>Последно теглене: {kogaPalno(fid.lastFetchAt)}</span>
              </div>

              {fid.lastError && (
                <p className="forma__greshka">
                  Последният опит се провали: {fid.lastError} Сервира се предишният файл.
                </p>
              )}

              {fid.intervalWarning && <p className="ei-preduprezhdenie">{fid.intervalWarning}</p>}

              <div className="ei-fid__deystviya">
                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  disabled={generirane.isPending}
                  onClick={() => generirane.mutate(fid.id)}
                >
                  Генерирай сега
                </button>
                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  onClick={() => redaktiray(fid)}
                >
                  Редактирай
                </button>
                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  disabled={spirane.isPending}
                  onClick={() => spirane.mutate(fid)}
                >
                  {fid.isActive ? 'Спри' : 'Пусни'}
                </button>
                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  onClick={() => setZaNovKlyuch(fid)}
                >
                  Нов ключ
                </button>
                <button
                  type="button"
                  className="forma__but forma__but--tih"
                  onClick={() => setZaIztrivane(fid)}
                >
                  Изтрий
                </button>
              </div>
            </div>
          ))}
        </>
      )}

      {forma && (
        <div className="ei-fid-forma">
          <h3>{forma.id ? 'Редакция на фид' : 'Нов фид'}</h3>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="ei-fid-ime">
              Име
            </label>
            <input
              id="ei-fid-ime"
              className="forma__vhod"
              value={forma.name}
              onChange={(sabitie) => setForma({ ...forma, name: sabitie.target.value })}
              placeholder="напр. „Google — целият каталог“"
            />
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="ei-fid-vid">
              Платформа
            </label>
            <select
              id="ei-fid-vid"
              className="forma__vhod"
              value={forma.kind}
              onChange={(sabitie) => setForma({ ...forma, kind: sabitie.target.value })}
            >
              {VIDOVE_FIDOVE.map((vid) => (
                <option key={vid.kod} value={vid.kod}>
                  {vid.etiket}
                </option>
              ))}
            </select>
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="ei-fid-format">
              Формат
            </label>
            <select
              id="ei-fid-format"
              className="forma__vhod"
              value={forma.format}
              onChange={(sabitie) => setForma({ ...forma, format: sabitie.target.value })}
            >
              {FORMATI_FIDOVE.map((edin) => (
                <option key={edin.kod} value={edin.kod}>
                  {edin.etiket}
                </option>
              ))}
            </select>
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="ei-fid-interval">
              Интервал на обновяване
            </label>
            <select
              id="ei-fid-interval"
              className="forma__vhod"
              value={forma.intervalMinutes}
              onChange={(sabitie) =>
                setForma({ ...forma, intervalMinutes: Number(sabitie.target.value) })}
            >
              {INTERVALI.map((edin) => (
                <option key={edin.minuti} value={edin.minuti}>
                  {edin.etiket}
                </option>
              ))}
            </select>
            <p className="forma__podskazka">
              Сървърът препоръчва интервал според броя продукти и предупреждава,
              когато избраният е по-чест.
            </p>
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor="ei-fid-kategoriya">
              Коя категория?
            </label>
            <select
              id="ei-fid-kategoriya"
              className="forma__vhod"
              value={forma.kategoriya}
              onChange={(sabitie) => setForma({ ...forma, kategoriya: sabitie.target.value })}
            >
              <option value="">Всички категории</option>
              {kategorii.map(({ vazel, roditeli }) => (
                <option key={vazel.id} value={vazel.id}>
                  {'— '.repeat(roditeli.length)}
                  {vazel.name}
                </option>
              ))}
            </select>
          </div>

          <label className="ei-otmetka">
            <input
              type="checkbox"
              checked={forma.includeOutOfStock}
              onChange={(sabitie) =>
                setForma({ ...forma, includeOutOfStock: sabitie.target.checked })}
            />
            Изчерпаните влизат като „out of stock“
          </label>

          <fieldset className="ei-fieldset">
            <legend>Кои полета влизат?</legend>
            {POLJA_NA_FIDA.map((pole) => (
              <label key={pole.kod} className="ei-otmetka">
                <input
                  type="checkbox"
                  checked={forma.polja.includes(pole.kod)}
                  onChange={(sabitie) =>
                    setForma({
                      ...forma,
                      polja: sabitie.target.checked
                        ? [...forma.polja, pole.kod]
                        : forma.polja.filter((edin) => edin !== pole.kod),
                    })}
                />
                {pole.etiket}
              </label>
            ))}
            <p className="forma__podskazka">
              Задължителните (ид, заглавие, описание, адрес, снимка, цена,
              наличност) влизат винаги.
            </p>
          </fieldset>

          <label className="ei-otmetka">
            <input
              type="checkbox"
              checked={forma.isActive}
              onChange={(sabitie) => setForma({ ...forma, isActive: sabitie.target.checked })}
            />
            Активен
          </label>

          <div className="ei-dolen-red">
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() => setForma(null)}
            >
              Откажи
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              disabled={!forma.name.trim() || zapis.isPending}
              onClick={() => zapis.mutate(forma)}
            >
              {forma.id ? 'Запази' : 'Създай фид'}
            </button>
          </div>
        </div>
      )}

      {zaIztrivane && (
        <Vapros
          title="Изтриване на фид"
          text={`Фидът „${zaIztrivane.name}“ и логът на тегленията му ще бъдат изтрити. Платформата, която тегли от адреса, ще получава 404.`}
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(zaIztrivane.id)}
          onClose={() => setZaIztrivane(null)}
        />
      )}

      {zaNovKlyuch && (
        <Vapros
          title="Нов таен ключ"
          text={`Старият адрес на „${zaNovKlyuch.name}“ ще спре да работи ВЕДНАГА. Новият трябва да се въведе наново в платформата.`}
          confirmLabel="Смени ключа"
          busy={klyuch.isPending}
          onConfirm={() => klyuch.mutate(zaNovKlyuch.id)}
          onClose={() => setZaNovKlyuch(null)}
        />
      )}
    </div>
  );
}
