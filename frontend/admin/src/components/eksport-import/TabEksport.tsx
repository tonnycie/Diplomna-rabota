import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { predayNaBrauzara } from '../../api/client';
import {
  FORMATI,
  generirayEksport,
  iztriyProfil,
  redaktirayProfil,
  sazdayProfil,
  SHABLONI,
  vzemiKoloni,
  vzemiProfili,
} from '../../api/eksport';
import type { EksportFiltri, EksportProfil, IzbranaKolona } from '../../api/eksport';
import { opishiGreshka } from '../../api/greshki';
import { splesni, vzemiDarvoto } from '../../api/kategorii';
import { VIDOVE_PRODUKTI } from '../../api/produkti';
import { Vapros } from '../Vapros';

interface TabEksportProps {
  /** „Стандартен експорт“ е нашият формат; „Други формати“ избира шаблона. */
  rezhim: 'standarten' | 'shabloni';

  /** Скритият таб не бива да държи фокуса и заявките си. */
  vidim: boolean;
}

/**
 * Експортният таб — еталонът е екранът на WooCommerce (`09-ui-prozorec.md`):
 * кои колони (с преименуване), кои видове продукти, коя категория, мета да/не,
 * формат, плюс запазване и зареждане на профили.
 */
export function TabEksport({ rezhim, vidim }: TabEksportProps) {
  const queryClient = useQueryClient();

  const [template, setTemplate] = useState(rezhim === 'shabloni' ? 'WooCommerce' : 'Nash');
  const [format, setFormat] = useState('ExcelBg');
  const [koloni, setKoloni] = useState<IzbranaKolona[]>([]);
  const [vidove, setVidove] = useState<string[]>([]);
  const [kategoriya, setKategoriya] = useState('');
  const [status, setStatus] = useState('all');
  const [sIzcherpani, setSIzcherpani] = useState(true);
  const [sMeta, setSMeta] = useState(false);

  const [profilId, setProfilId] = useState('');
  const [imeNaProfila, setImeNaProfila] = useState('');
  const [zaIztrivane, setZaIztrivane] = useState<EksportProfil | null>(null);

  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const nalichniKoloni = useQuery({
    queryKey: ['eksport', 'koloni', template],
    queryFn: () => vzemiKoloni(template),
    enabled: vidim,
    staleTime: Infinity,
  });

  const profili = useQuery({
    queryKey: ['eksport', 'profili'],
    queryFn: vzemiProfili,
    enabled: vidim,
  });

  const darvo = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    enabled: vidim,
  });

  // Колоните по подразбиране за шаблона — докато човекът не е заредил профил.
  useEffect(() => {
    if (nalichniKoloni.data && !profilId) {
      setKoloni(nalichniKoloni.data.map((kolona) => ({
        key: kolona.key,
        fileName: kolona.name,
        included: true,
      })));
    }
  }, [nalichniKoloni.data, profilId]);

  const kategorii = useMemo(
    () => (darvo.data ? splesni(darvo.data) : []),
    [darvo.data],
  );

  /** Мета колоните се показват само при „мета: да“ — както ги пише и сървърът. */
  const metaKlyuchove = useMemo(
    () => new Set((nalichniKoloni.data ?? []).filter((kolona) => kolona.meta).map((kolona) => kolona.key)),
    [nalichniKoloni.data],
  );

  function filtrite(): EksportFiltri {
    return {
      categoryIds: kategoriya ? [kategoriya] : null,
      kinds: vidove.length > 0 ? vidove : null,
      status: status === 'all' ? null : status,
      includeOutOfStock: sIzcherpani,
    };
  }

  function zarediProfil(profil: EksportProfil) {
    setProfilId(profil.id);
    setImeNaProfila(profil.name);
    setTemplate(profil.template);
    setFormat(profil.format);
    setKoloni(profil.columns);
    setVidove(profil.filters.kinds ?? []);
    setKategoriya(profil.filters.categoryIds?.[0] ?? '');
    setStatus(profil.filters.status ?? 'all');
    setSIzcherpani(profil.filters.includeOutOfStock ?? true);
    setSMeta(profil.includeMeta);
    setSaobshtenie(null);
    setProblem(null);
  }

  function otProfila(id: string) {
    if (!id) {
      setProfilId('');
      setImeNaProfila('');
      return;
    }

    const profil = profili.data?.find((edin) => edin.id === id);

    if (profil) {
      zarediProfil(profil);
    }
  }

  const generirane = useMutation({
    mutationFn: () =>
      generirayEksport({
        template,
        format,
        columns: koloni,
        filters: filtrite(),
        includeMeta: sMeta,
      }),
    onSuccess: (fayl) => {
      predayNaBrauzara(fayl);
      setProblem(null);
      setSaobshtenie(
        fayl.redove === null
          ? 'Файлът е генериран.'
          : `Файлът е генериран: ${fayl.redove} реда (${fayl.produkti} продукта).`,
      );
    },
    onError: (greshka) => {
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const zapisNaProfil = useMutation({
    mutationFn: () => {
      const telo = {
        name: imeNaProfila.trim(),
        template,
        format,
        columns: koloni,
        filters: filtrite(),
        includeMeta: sMeta,
      };

      return profilId ? redaktirayProfil(profilId, telo) : sazdayProfil(telo);
    },
    onSuccess: (profil) => {
      void queryClient.invalidateQueries({ queryKey: ['eksport', 'profili'] });
      setProfilId(profil.id);
      setProblem(null);
      setSaobshtenie(`Профилът „${profil.name}“ е запазен.`);
    },
    onError: (greshka) => {
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyProfil(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['eksport', 'profili'] });
      setZaIztrivane(null);
      setProfilId('');
      setImeNaProfila('');
      setSaobshtenie('Профилът е изтрит.');
    },
    onError: (greshka) => {
      setZaIztrivane(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  function smeniKolona(key: string, promyana: Partial<IzbranaKolona>) {
    setKoloni((predishni) =>
      predishni.map((kolona) => (kolona.key === key ? { ...kolona, ...promyana } : kolona)));
  }

  const vidimiKoloni = koloni.filter((kolona) => sMeta || !metaKlyuchove.has(kolona.key));

  return (
    <div className="ei-eksport">
      <div className="ei-eksport__nastroyki">
        {rezhim === 'shabloni' && (
          <div className="forma__pole">
            <label className="forma__etiket" htmlFor={`ei-shablon-${rezhim}`}>
              Целеви шаблон
            </label>
            <select
              id={`ei-shablon-${rezhim}`}
              className="forma__vhod"
              value={template}
              onChange={(sabitie) => {
                setTemplate(sabitie.target.value);
                // Нов шаблон значи неговите колони по подразбиране.
                setProfilId('');
              }}
            >
              {SHABLONI.map((shablon) => (
                <option key={shablon.kod} value={shablon.kod}>
                  {shablon.etiket}
                </option>
              ))}
            </select>
          </div>
        )}

        <div className="forma__pole">
          <label className="forma__etiket" htmlFor={`ei-format-${rezhim}`}>
            Формат на файла
          </label>
          <select
            id={`ei-format-${rezhim}`}
            className="forma__vhod"
            value={format}
            onChange={(sabitie) => setFormat(sabitie.target.value)}
          >
            {FORMATI.map((edin) => (
              <option key={edin.kod} value={edin.kod}>
                {edin.etiket}
              </option>
            ))}
          </select>
        </div>

        <div className="forma__pole">
          <label className="forma__etiket" htmlFor={`ei-kategoriya-${rezhim}`}>
            Коя категория?
          </label>
          <select
            id={`ei-kategoriya-${rezhim}`}
            className="forma__vhod"
            value={kategoriya}
            onChange={(sabitie) => setKategoriya(sabitie.target.value)}
          >
            <option value="">Всички категории</option>
            {kategorii.map(({ vazel, roditeli }) => (
              <option key={vazel.id} value={vazel.id}>
                {'— '.repeat(roditeli.length)}
                {vazel.name}
              </option>
            ))}
          </select>
          <p className="forma__podskazka">Избраната влиза с подкатегориите си.</p>
        </div>

        <div className="forma__pole">
          <label className="forma__etiket" htmlFor={`ei-status-${rezhim}`}>
            Кои продукти?
          </label>
          <select
            id={`ei-status-${rezhim}`}
            className="forma__vhod"
            value={status}
            onChange={(sabitie) => setStatus(sabitie.target.value)}
          >
            <option value="all">Всички (без кошчето)</option>
            <option value="published">Само публикуваните</option>
            <option value="Draft">Само черновите</option>
          </select>
        </div>

        <fieldset className="ei-fieldset">
          <legend>Кои видове продукти?</legend>
          {VIDOVE_PRODUKTI.map((vid) => (
            <label key={vid.kod} className="ei-otmetka">
              <input
                type="checkbox"
                checked={vidove.length === 0 || vidove.includes(vid.kod)}
                onChange={(sabitie) => {
                  setVidove((predishni) => {
                    // Празен списък значи „всички“; първото изключване
                    // материализира останалите.
                    const realni = predishni.length === 0
                      ? VIDOVE_PRODUKTI.map((edin) => edin.kod)
                      : predishni;

                    const novi = sabitie.target.checked
                      ? [...realni, vid.kod]
                      : realni.filter((edin) => edin !== vid.kod);

                    return novi.length === VIDOVE_PRODUKTI.length ? [] : novi;
                  });
                }}
              />
              {vid.etiket}
            </label>
          ))}
        </fieldset>

        <label className="ei-otmetka">
          <input
            type="checkbox"
            checked={sIzcherpani}
            onChange={(sabitie) => setSIzcherpani(sabitie.target.checked)}
          />
          Включи изчерпаните
        </label>

        <label className="ei-otmetka">
          <input
            type="checkbox"
            checked={sMeta}
            onChange={(sabitie) => setSMeta(sabitie.target.checked)}
          />
          Мета/SEO колони
        </label>

        {/* --- Профилите ------------------------------------------------- */}
        <div className="ei-profili">
          <div className="forma__pole">
            <label className="forma__etiket" htmlFor={`ei-profil-${rezhim}`}>
              Запазен профил
            </label>
            <select
              id={`ei-profil-${rezhim}`}
              className="forma__vhod"
              value={profilId}
              onChange={(sabitie) => otProfila(sabitie.target.value)}
            >
              <option value="">— Нов профил —</option>
              {(profili.data ?? []).map((profil) => (
                <option key={profil.id} value={profil.id}>
                  {profil.name}
                </option>
              ))}
            </select>
          </div>

          <div className="forma__pole">
            <label className="forma__etiket" htmlFor={`ei-profil-ime-${rezhim}`}>
              Име на профила
            </label>
            <input
              id={`ei-profil-ime-${rezhim}`}
              className="forma__vhod"
              value={imeNaProfila}
              onChange={(sabitie) => setImeNaProfila(sabitie.target.value)}
              placeholder="напр. „За счетоводството“"
            />
          </div>

          <div className="ei-profili__butoni">
            <button
              type="button"
              className="forma__but forma__but--tih"
              disabled={!imeNaProfila.trim() || zapisNaProfil.isPending}
              onClick={() => zapisNaProfil.mutate()}
            >
              {profilId ? 'Запази промените' : 'Запази като профил'}
            </button>

            {profilId && (
              <button
                type="button"
                className="forma__but forma__but--tih"
                onClick={() => {
                  const profil = profili.data?.find((edin) => edin.id === profilId);

                  if (profil) {
                    setZaIztrivane(profil);
                  }
                }}
              >
                Изтрий профила
              </button>
            )}
          </div>
        </div>
      </div>

      {/* --- Колоните ---------------------------------------------------- */}
      <div className="ei-eksport__koloni">
        <div className="ei-koloni__glava">
          <h3>Кои колони да бъдат експортирани?</h3>
          <div className="ei-koloni__vsichki">
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() =>
                setKoloni((predishni) => predishni.map((kolona) => ({ ...kolona, included: true })))}
            >
              Всички
            </button>
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() =>
                setKoloni((predishni) =>
                  predishni.map((kolona) => ({ ...kolona, included: false })))}
            >
              Никоя
            </button>
          </div>
        </div>

        <table className="ei-tablica">
          <thead>
            <tr>
              <th scope="col">Колона</th>
              <th scope="col">Име на колоната във файла</th>
            </tr>
          </thead>
          <tbody>
            {vidimiKoloni.map((kolona) => {
              const opisanie = nalichniKoloni.data?.find((edna) => edna.key === kolona.key);

              return (
                <tr key={kolona.key}>
                  <td>
                    <label className="ei-otmetka">
                      <input
                        type="checkbox"
                        checked={kolona.included}
                        onChange={(sabitie) =>
                          smeniKolona(kolona.key, { included: sabitie.target.checked })}
                      />
                      {opisanie?.name ?? kolona.key}
                      {opisanie?.dynamic && (
                        <span className="ei-belezhka"> (разгъва се по атрибутите)</span>
                      )}
                    </label>
                  </td>
                  <td>
                    <input
                      className="forma__vhod ei-preimenuvane"
                      value={kolona.fileName}
                      disabled={!kolona.included || opisanie?.dynamic}
                      aria-label={`Име във файла на „${opisanie?.name ?? kolona.key}“`}
                      onChange={(sabitie) =>
                        smeniKolona(kolona.key, { fileName: sabitie.target.value })}
                    />
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      {/* --- Долният ред ---------------------------------------------------- */}
      <div className="ei-dolen-red">
        {problem && <p className="forma__greshka">{problem}</p>}
        {saobshtenie && <p className="ei-uspeh">{saobshtenie}</p>}

        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={generirane.isPending}
          onClick={() => generirane.mutate()}
        >
          {generirane.isPending ? 'Генериране…' : 'Генериране на файл'}
        </button>
      </div>

      {zaIztrivane && (
        <Vapros
          title="Изтриване на профил"
          text={`Профилът „${zaIztrivane.name}“ ще бъде изтрит. Историята на експортите остава.`}
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(zaIztrivane.id)}
          onClose={() => setZaIztrivane(null)}
        />
      )}
    </div>
  );
}
