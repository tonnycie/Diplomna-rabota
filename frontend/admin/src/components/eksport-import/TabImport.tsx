import { useRef, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';

import { predayNaBrauzara, svaliFayl } from '../../api/client';
import { opishiGreshka } from '../../api/greshki';
import {
  adresNaGreshkite,
  imeNaIztochnik,
  imeNaSastoyanieNaImport,
  IZTOCHNICI,
  kachiImporten,
  otkazhiImporta,
  pregledNaImporta,
  pusniImporta,
  vzemiGreshkite,
  vzemiImport,
} from '../../api/import';
import type { ImportKachen, ImportNastroyki, ImportPregled } from '../../api/import';

interface TabImportProps {
  vidim: boolean;
}

type Stapka = 'kachvane' | 'mapvane' | 'pregled' | 'izpalnenie';

const NE_IMPORTIRAY = '';

/**
 * Табът „Импорт“ — стъпковият поток на WooCommerce (`09-ui-prozorec.md`):
 * качване → съпоставяне на колоните (с предложеното мапване и примери от
 * файла) → преглед (dry run, нищо не е писано) → пускане като фонова задача с
 * прогрес → отчет.
 */
export function TabImport({ vidim }: TabImportProps) {
  const [stapka, setStapka] = useState<Stapka>('kachvane');
  const [kachen, setKachen] = useState<ImportKachen | null>(null);
  const [mapvane, setMapvane] = useState<Record<number, string>>({});
  const [valuta, setValuta] = useState('EUR');
  const [iztochnik, setIztochnik] = useState('WooCommerce');
  const [pregled, setPregled] = useState<ImportPregled | null>(null);
  const [procentKachvane, setProcentKachvane] = useState<number | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const faylRef = useRef<HTMLInputElement>(null);

  // Прогресът: панелът пита периодично, докато задачата върви (протичането
  // от промпта — `GET /api/import-runs/{id}`).
  const run = useQuery({
    queryKey: ['import', 'run', kachen?.runId],
    queryFn: () => vzemiImport(kachen!.runId),
    enabled: vidim && stapka === 'izpalnenie' && kachen !== null,
    refetchInterval: (zapitvane) =>
      zapitvane.state.data?.status === 'Running' || zapitvane.state.data?.status === 'Uploaded'
        ? 1500
        : false,
  });

  const greshki = useQuery({
    queryKey: ['import', 'greshki', kachen?.runId],
    queryFn: () => vzemiGreshkite(kachen!.runId),
    enabled:
      vidim
      && stapka === 'izpalnenie'
      && kachen !== null
      && run.data?.status !== undefined
      && run.data.status !== 'Running',
  });

  function nastroykite(): ImportNastroyki {
    return {
      source: iztochnik,
      currency: valuta,
      mapping: kachen
        ? kachen.columns.map((kolona) => ({
          index: kolona.index,
          field: mapvane[kolona.index] || null,
        }))
        : [],
    };
  }

  const kachvane = useMutation({
    mutationFn: (fayl: File) => kachiImporten(fayl, setProcentKachvane),
    onSuccess: (otgovor) => {
      setKachen(otgovor);
      setIztochnik(otgovor.source);

      const predlozheno: Record<number, string> = {};

      for (const kolona of otgovor.columns) {
        predlozheno[kolona.index] = kolona.suggestedField ?? NE_IMPORTIRAY;
      }

      setMapvane(predlozheno);
      setPregled(null);
      setProblem(null);
      setProcentKachvane(null);
      setStapka('mapvane');
    },
    onError: (greshka) => {
      setProcentKachvane(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const pregledat = useMutation({
    mutationFn: () => pregledNaImporta(kachen!.runId, nastroykite()),
    onSuccess: (otgovor) => {
      setPregled(otgovor);
      setProblem(null);
      setStapka('pregled');
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const puskane = useMutation({
    mutationFn: () => pusniImporta(kachen!.runId, nastroykite()),
    onSuccess: () => {
      setProblem(null);
      setStapka('izpalnenie');
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const otkaz = useMutation({
    mutationFn: () => otkazhiImporta(kachen!.runId),
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const svalyane = useMutation({
    mutationFn: () => svaliFayl(adresNaGreshkite(kachen!.runId)),
    onSuccess: predayNaBrauzara,
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  function otnachalo() {
    setStapka('kachvane');
    setKachen(null);
    setMapvane({});
    setPregled(null);
    setProblem(null);

    if (faylRef.current) {
      faylRef.current.value = '';
    }
  }

  const tekushtRun = run.data;
  const varvi = stapka === 'izpalnenie'
    && (tekushtRun === undefined || tekushtRun.status === 'Running' || tekushtRun.status === 'Uploaded');

  return (
    <div className="ei-import">
      {problem && <p className="forma__greshka">{problem}</p>}

      {/* --- 1. Качване -------------------------------------------------- */}
      {stapka === 'kachvane' && (
        <div className="ei-import__kachvane">
          <h3>Качи файл за импорт</h3>
          <p className="forma__opisanie">
            Приемат се CSV файлове от WooCommerce, Magento и нашия формат, до
            50 MB. Източникът се разпознава от заглавния ред — после го
            потвърждаваш на стъпката със съпоставянето.
          </p>

          <input
            ref={faylRef}
            type="file"
            accept=".csv,text/csv"
            aria-label="CSV файл за импорт"
            onChange={(sabitie) => {
              const fayl = sabitie.target.files?.[0];

              if (fayl) {
                kachvane.mutate(fayl);
              }
            }}
          />

          {procentKachvane !== null && (
            <p className="forma__opisanie">Качване… {procentKachvane}%</p>
          )}
        </div>
      )}

      {/* --- 2. Съпоставяне ----------------------------------------------- */}
      {stapka === 'mapvane' && kachen && (
        <div className="ei-import__mapvane">
          <h3>Съпоставяне на колоните</h3>
          <p className="forma__opisanie">
            „{kachen.fileName}“ — разпознат като {imeNaIztochnik(kachen.source)},{' '}
            {kachen.totalRows} реда. Колона без наше поле не се импортира.
          </p>

          <div className="ei-import__nastroyki">
            <div className="forma__pole">
              <label className="forma__etiket" htmlFor="ei-iztochnik">
                Източник
              </label>
              <select
                id="ei-iztochnik"
                className="forma__vhod"
                value={iztochnik}
                onChange={(sabitie) => setIztochnik(sabitie.target.value)}
              >
                {IZTOCHNICI.map((edin) => (
                  <option key={edin.kod} value={edin.kod}>
                    {edin.etiket}
                  </option>
                ))}
              </select>
            </div>

            <div className="forma__pole">
              <label className="forma__etiket" htmlFor="ei-valuta">
                Валута на файла
              </label>
              <select
                id="ei-valuta"
                className="forma__vhod"
                value={valuta}
                onChange={(sabitie) => setValuta(sabitie.target.value)}
              >
                <option value="EUR">EUR — евро</option>
                <option value="BGN">BGN — лева (по курс 1,95583)</option>
              </select>
              <p className="forma__podskazka">
                В каква валута са цените във файла. При лева се превалутира по
                фиксирания курс.
              </p>
            </div>
          </div>

          <table className="ei-tablica">
            <thead>
              <tr>
                <th scope="col">Колона от файла</th>
                <th scope="col">Примери</th>
                <th scope="col">Наше поле</th>
              </tr>
            </thead>
            <tbody>
              {kachen.columns.map((kolona) => (
                <tr key={kolona.index}>
                  <td>{kolona.header}</td>
                  <td className="ei-primeri">{kolona.samples.join(' · ') || '—'}</td>
                  <td>
                    <select
                      className="forma__vhod"
                      aria-label={`Наше поле за „${kolona.header}“`}
                      value={mapvane[kolona.index] ?? NE_IMPORTIRAY}
                      onChange={(sabitie) =>
                        setMapvane((predishno) => ({
                          ...predishno,
                          [kolona.index]: sabitie.target.value,
                        }))}
                    >
                      <option value={NE_IMPORTIRAY}>— Не импортирай —</option>
                      {kachen.fields.map((pole) => (
                        <option key={pole.key} value={pole.key}>
                          {pole.label}
                        </option>
                      ))}
                    </select>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          <div className="ei-dolen-red">
            <button type="button" className="forma__but forma__but--tih" onClick={otnachalo}>
              Друг файл
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              disabled={pregledat.isPending}
              onClick={() => pregledat.mutate()}
            >
              Преглед преди запис
            </button>
          </div>
        </div>
      )}

      {/* --- 3. Преглед (dry run) ------------------------------------------ */}
      {stapka === 'pregled' && pregled && (
        <div className="ei-import__pregled">
          <h3>Преглед преди запис</h3>
          <p className="forma__opisanie">
            Нищо още не е записано. От {pregled.totalProducts} продукта:{' '}
            <strong>{pregled.willCreate} нови</strong>,{' '}
            <strong>{pregled.willUpdate} за обновяване</strong>, {pregled.willSkip} пропуснати,{' '}
            {pregled.rowErrors} реда с грешки.
          </p>

          {(pregled.newCategories.length > 0
            || pregled.newBrands.length > 0
            || pregled.newTags.length > 0) && (
            <p className="ei-preduprezhdenie">
              Ще бъдат създадени, СКРИТИ, за преглед след импорта:{' '}
              {[
                ...pregled.newCategories.map((pat) => `категория „${pat}“`),
                ...pregled.newBrands.map((ime) => `марка „${ime}“`),
                ...pregled.newTags.map((ime) => `етикет „${ime}“`),
              ].join(', ')}
              .
            </p>
          )}

          <table className="ei-tablica">
            <thead>
              <tr>
                <th scope="col">Ред</th>
                <th scope="col">Продукт</th>
                <th scope="col">Код</th>
                <th scope="col">Какво ще стане</th>
              </tr>
            </thead>
            <tbody>
              {pregled.preview.map((red) => (
                <tr key={red.rowNumber}>
                  <td>{red.rowNumber}</td>
                  <td>{red.name || '—'}</td>
                  <td>{red.sku ?? '—'}</td>
                  <td>
                    {red.action === 'create' && 'нов продукт (чернова)'}
                    {red.action === 'update' && 'обновяване'}
                    {red.action === 'skip' && `пропуснат${red.note ? `: ${red.note}` : ''}`}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {pregled.errors.length > 0 && (
            <>
              <h4>Първите грешки и предупреждения</h4>
              <ul className="ei-greshki">
                {pregled.errors.map((greshka, broy) => (
                  // eslint-disable-next-line react/no-array-index-key
                  <li key={broy}>
                    Ред {greshka.rowNumber}: {greshka.message}
                  </li>
                ))}
              </ul>
            </>
          )}

          <div className="ei-dolen-red">
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() => setStapka('mapvane')}
            >
              Назад към съпоставянето
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              disabled={puskane.isPending}
              onClick={() => puskane.mutate()}
            >
              Пусни импорта
            </button>
          </div>
        </div>
      )}

      {/* --- 4. Изпълнение и отчет ------------------------------------------ */}
      {stapka === 'izpalnenie' && kachen && (
        <div className="ei-import__izpalnenie">
          <h3>{varvi ? 'Импортът тече…' : 'Отчет за импорта'}</h3>

          {tekushtRun && (
            <>
              <p className="forma__opisanie">
                „{tekushtRun.fileName}“ · {imeNaIztochnik(tekushtRun.source)} ·{' '}
                {imeNaSastoyanieNaImport(tekushtRun.status)}
              </p>

              <progress
                className="ei-progres"
                max={Math.max(tekushtRun.totalProducts, 1)}
                value={varvi ? tekushtRun.processed : Math.max(tekushtRun.totalProducts, 1)}
                aria-label="Докъде е стигнал импортът"
              />

              <dl className="ei-otchet">
                <div>
                  <dt>Създадени</dt>
                  <dd>{tekushtRun.created}</dd>
                </div>
                <div>
                  <dt>Обновени</dt>
                  <dd>{tekushtRun.updated}</dd>
                </div>
                <div>
                  <dt>Пропуснати</dt>
                  <dd>{tekushtRun.skipped}</dd>
                </div>
                <div>
                  <dt>Грешки</dt>
                  <dd>{tekushtRun.errors}</dd>
                </div>
                <div>
                  <dt>Снимки</dt>
                  <dd>
                    {tekushtRun.imagesDownloaded} изтеглени
                    {tekushtRun.imagesFailed > 0 && `, ${tekushtRun.imagesFailed} провалени`}
                  </dd>
                </div>
              </dl>

              {!varvi && tekushtRun.report && (
                <>
                  {(tekushtRun.report.createdCategories.length > 0
                    || tekushtRun.report.createdBrands.length > 0
                    || tekushtRun.report.createdTags.length > 0
                    || tekushtRun.report.createdSeries.length > 0) && (
                    <p className="ei-preduprezhdenie">
                      Създадени СКРИТИ, за преглед и активиране:{' '}
                      {[
                        ...tekushtRun.report.createdCategories.map((pat) => `категория „${pat}“`),
                        ...tekushtRun.report.createdBrands.map((ime) => `марка „${ime}“`),
                        ...tekushtRun.report.createdTags.map((ime) => `етикет „${ime}“`),
                        ...tekushtRun.report.createdSeries.map((ime) => `серия „${ime}“`),
                      ].join(', ')}
                      .
                    </p>
                  )}
                </>
              )}

              {!varvi && greshki.data && greshki.data.length > 0 && (
                <>
                  <h4>Грешки и предупреждения по ред</h4>
                  <ul className="ei-greshki">
                    {greshki.data.slice(0, 30).map((greshka, broy) => (
                      // eslint-disable-next-line react/no-array-index-key
                      <li key={broy}>
                        Ред {greshka.rowNumber}: {greshka.message}
                        {greshka.warning ? ' (предупреждение)' : ''}
                      </li>
                    ))}
                  </ul>
                  {greshki.data.length > 30 && (
                    <p className="forma__opisanie">
                      Показани са първите 30 от {greshki.data.length} — целият отчет е в
                      сваляемия файл.
                    </p>
                  )}
                </>
              )}
            </>
          )}

          <div className="ei-dolen-red">
            {varvi ? (
              <button
                type="button"
                className="forma__but forma__but--tih"
                disabled={otkaz.isPending}
                onClick={() => otkaz.mutate()}
              >
                Спри между два продукта
              </button>
            ) : (
              <>
                {greshki.data && greshki.data.length > 0 && (
                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={svalyane.isPending}
                    onClick={() => svalyane.mutate()}
                  >
                    Свали отчета за грешките
                  </button>
                )}
                <button
                  type="button"
                  className="forma__but forma__but--glaven"
                  onClick={otnachalo}
                >
                  Нов импорт
                </button>
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
