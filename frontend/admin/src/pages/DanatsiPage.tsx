import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { evro } from '@shared/pari';

import { ApiError } from '../api/client';
import { iztriyGodina, vzemiDanatsi, zapishiDds, zapishiGodina } from '../api/danatsi';
import type { TaxSettings, TaxYear } from '../api/danatsi';
import { opishiGreshka } from '../api/greshki';
import { Pole } from '../components/Pole';
import { Vapros } from '../components/Vapros';
import {
  STAVKA_ET,
  VIDOVE_NA_FIRMATA,
  drobVProcent,
  greshkaNaProcenta,
  novaGodina,
  procentVDrob,
} from '../danatsiVPole';

import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './Nastroyki.css';

/**
 * „Данъци“ (задача „… данъци и „Печалба““, Етап 6, Р321–Р324): регистрацията и
 * ставката на ДДС за новите поръчки и данъците върху печалбата по години.
 *
 * На екрана са проценти („20“), в заявката — десетична дроб (`0.20`); превръщането е
 * чистата функция `procentVDrob`. Сметките (примерът за 1 000 €) са на сървъра.
 */
export function DanatsiPage() {
  const opashka = useQueryClient();
  const { data, isPending, error } = useQuery({ queryKey: ['danatsi'], queryFn: vzemiDanatsi });
  const [novi, setNovi] = useState<TaxYear[]>([]);
  const [zaTriene, setZaTriene] = useState<number | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const triene = useMutation({
    mutationFn: (godina: number) => iztriyGodina(godina),
    onSuccess: (sled) => {
      opashka.setQueryData(['danatsi'], sled);
      setZaTriene(null);
      setProblem(null);
    },
    onError: (greshka) => {
      setZaTriene(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  if (isPending) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (error || !data) {
    return <p className="taks-forma__problem" role="alert">{opishiGreshka(error)}</p>;
  }

  const tekushta = data.example.year;
  const vsichki = [...data.years, ...novi.filter((nova) => !data.years.some((red) => red.year === nova.year))]
    .sort((a, b) => a.year - b.year);

  function priet(sled: TaxSettings, godina?: number) {
    opashka.setQueryData(['danatsi'], sled);
    setProblem(null);

    if (godina !== undefined) {
      setNovi((predi) => predi.filter((red) => red.year !== godina));
    }
  }

  return (
    <section>
      <h1 style={{ fontSize: 26, marginBottom: 8 }}>Данъци</h1>

      <p style={{ color: 'var(--ink2)', fontSize: 14, maxWidth: 680 }}>
        ДДС за новите поръчки и данъците върху печалбата, с които „Анализи → Печалба“ смята
        колко остава.
      </p>

      {problem && (
        <p className="taks-forma__problem" role="alert" style={{ marginTop: 14 }}>
          {problem}
        </p>
      )}

      <h2 className="nastr__podglava">ДДС</h2>
      <DdsForma vat={data.vat} priet={priet} />

      <h2 className="nastr__podglava">Данък върху печалбата, по години</h2>

      <table className="nastr__tablica">
        <thead>
          <tr>
            <th>Година</th>
            <th>Вид на фирмата</th>
            <th>Данък върху печалбата (%)</th>
            <th>Данък върху дивидента (%)</th>
            <th aria-label="Действия" />
          </tr>
        </thead>
        <tbody>
          {vsichki.map((godina) => (
            <RedNaGodina
              key={godina.year}
              godina={godina}
              nova={novi.some((red) => red.year === godina.year) && !data.years.some((red) => red.year === godina.year)}
              priet={(sled) => priet(sled, godina.year)}
              otkazhi={() => setNovi((predi) => predi.filter((red) => red.year !== godina.year))}
              iztriy={() => setZaTriene(godina.year)}
            />
          ))}
        </tbody>
      </table>

      <button
        type="button"
        className="nastr__dobavi"
        onClick={() => {
          const sled = novaGodina(vsichki, tekushta);

          if (!vsichki.some((red) => red.year === sled.year)) {
            setNovi((predi) => [...predi, { ...sled, isDefault: false }]);
          }
        }}
      >
        + Добави година
      </button>

      <p className="forma__podskazka" style={{ marginTop: 18, maxWidth: 680 }}>
        Година без свой ред взима ставките на най-близката по-ранна, а без такава — фирма, 10%
        върху печалбата и 5% върху дивидента.
      </p>

      <div className="nastr__primer">
        <p>
          От <strong>{evro(data.example.profit)}</strong> печалба за {data.example.year}: данък{' '}
          <strong>{evro(data.example.profitTax)}</strong>, дивидент{' '}
          <strong>{evro(data.example.dividendTax)}</strong>, остават{' '}
          <strong>{evro(data.example.left)}</strong>.
        </p>
        <p className="forma__podskazka">Ставките са ориентир за анализите. Провери ги със счетоводител.</p>
      </div>

      {zaTriene !== null && (
        <Vapros
          title="Изтриване на година"
          text={`Да изтрия ли ставките за ${zaTriene}? Годината ще вземе ставките на най-близката по-ранна.`}
          confirmLabel="Изтрий"
          busy={triene.isPending}
          onClose={() => setZaTriene(null)}
          onConfirm={() => triene.mutate(zaTriene)}
        />
      )}
    </section>
  );
}

/** Регистрацията и ставката; отказът на сървъра — до полето. */
function DdsForma({ vat, priet }: { vat: TaxSettings['vat']; priet: (sled: TaxSettings) => void }) {
  const [registrirana, setRegistrirana] = useState(vat.registered);
  const [stavka, setStavka] = useState(drobVProcent(vat.rate));
  const [pokazhi, setPokazhi] = useState(false);

  useEffect(() => {
    setRegistrirana(vat.registered);
    setStavka(drobVProcent(vat.rate));
  }, [vat.registered, vat.rate]);

  const zapis = useMutation({
    mutationFn: zapishiDds,
    onSuccess: (sled) => {
      setPokazhi(false);
      priet(sled);
    },
  });

  const proverka = greshkaNaProcenta(stavka);
  const otSarvara = zapis.error instanceof ApiError && zapis.error.code?.startsWith('tax.') ? zapis.error.message : undefined;
  const greshka = (pokazhi ? proverka : undefined) ?? otSarvara;
  const promeneno = registrirana !== vat.registered || procentVDrob(stavka) !== vat.rate;

  function zapazi(sabitie: FormEvent) {
    sabitie.preventDefault();
    setPokazhi(true);

    if (proverka !== undefined || zapis.isPending) {
      return;
    }

    zapis.mutate({ registered: registrirana, rate: procentVDrob(stavka) ?? null });
  }

  return (
    <form onSubmit={zapazi} noValidate style={{ maxWidth: 680 }}>
      <label className="forma__kutiyka">
        <input
          type="checkbox"
          checked={registrirana}
          onChange={(sabitie) => setRegistrirana(sabitie.target.checked)}
        />
        Фирмата е регистрирана по ДДС
      </label>

      <Pole
        id="dds-stavka"
        label="Ставка (%)"
        required
        hint="Важи за новите поръчки. Цените не се сменят — те са крайни, а данъкът се смята отвътре. Без регистрация новите поръчки са с ДДС 0; старите пазят своята ставка."
        error={greshka}
      >
        {(pole) => (
          <input
            {...pole}
            className="forma__vhod"
            type="text"
            inputMode="decimal"
            autoComplete="off"
            value={stavka}
            onChange={(sabitie) => setStavka(sabitie.target.value)}
            onBlur={() => setPokazhi(true)}
          />
        )}
      </Pole>

      {zapis.error && otSarvara === undefined && (
        <p className="taks-forma__problem" role="alert">{opishiGreshka(zapis.error)}</p>
      )}

      <button type="submit" className="forma__but forma__but--glaven" disabled={!promeneno || zapis.isPending}>
        {zapis.isPending ? 'Записваме…' : 'Запази'}
      </button>
      {zapis.isSuccess && !promeneno && <span className="forma__podskazka" style={{ marginLeft: 10 }}>Записано.</span>}
    </form>
  );
}

/** Един ред от годините: видът, двете ставки, „Запази“ и „Изтрий“. */
function RedNaGodina({
  godina,
  nova,
  priet,
  otkazhi,
  iztriy,
}: {
  godina: TaxYear;
  nova: boolean;
  priet: (sled: TaxSettings) => void;
  otkazhi: () => void;
  iztriy: () => void;
}) {
  const [vid, setVid] = useState(godina.legalForm);
  const [pechalba, setPechalba] = useState(drobVProcent(godina.profitRate));
  const [dividend, setDividend] = useState(drobVProcent(godina.dividendRate));
  const [pokazhi, setPokazhi] = useState(false);

  useEffect(() => {
    setVid(godina.legalForm);
    setPechalba(drobVProcent(godina.profitRate));
    setDividend(drobVProcent(godina.dividendRate));
  }, [godina.legalForm, godina.profitRate, godina.dividendRate]);

  const zapis = useMutation({
    mutationFn: () =>
      zapishiGodina(godina.year, {
        legalForm: vid,
        profitRate: procentVDrob(pechalba) ?? 0,
        dividendRate: vid === 'SoleTrader' ? 0 : procentVDrob(dividend) ?? 0,
      }),
    onSuccess: (sled) => {
      setPokazhi(false);
      priet(sled);
    },
  });

  const et = vid === 'SoleTrader';
  const greshkaPechalba = pokazhi ? greshkaNaProcenta(pechalba) : undefined;
  const greshkaDividend = pokazhi && !et ? greshkaNaProcenta(dividend) : undefined;
  const otSarvara = zapis.error ? opishiGreshka(zapis.error) : null;
  const promeneno = nova
    || godina.isDefault
    || vid !== godina.legalForm
    || procentVDrob(pechalba) !== godina.profitRate
    || (!et && procentVDrob(dividend) !== godina.dividendRate);

  function zapazi() {
    setPokazhi(true);

    if (greshkaNaProcenta(pechalba) !== undefined || (!et && greshkaNaProcenta(dividend) !== undefined)) {
      return;
    }

    zapis.mutate();
  }

  return (
    <tr>
      <td>
        <strong>{godina.year}</strong>
        {godina.isDefault && !nova && <div className="nastr__dreben">подразбиране — без свой ред</div>}
      </td>
      <td>
        <select
          className="forma__vhod"
          aria-label={`Вид на фирмата за ${godina.year}`}
          value={vid}
          onChange={(sabitie) => {
            setVid(sabitie.target.value);

            // ЕТ: 15% и без дивидент — печалбата е доход на човека.
            if (sabitie.target.value === 'SoleTrader') {
              setPechalba(drobVProcent(STAVKA_ET));
            }
          }}
        >
          {VIDOVE_NA_FIRMATA.map((red) => (
            <option key={red.kod} value={red.kod}>
              {red.ime}
            </option>
          ))}
        </select>
      </td>
      <td>
        <input
          className="forma__vhod"
          type="text"
          inputMode="decimal"
          aria-label={`Данък върху печалбата за ${godina.year} (%)`}
          aria-invalid={greshkaPechalba ? true : undefined}
          value={pechalba}
          onChange={(sabitie) => setPechalba(sabitie.target.value)}
        />
        {greshkaPechalba && <p className="forma__greshka">{greshkaPechalba}</p>}
      </td>
      <td>
        {et ? (
          <span className="nastr__dreben">при ЕТ няма</span>
        ) : (
          <>
            <input
              className="forma__vhod"
              type="text"
              inputMode="decimal"
              aria-label={`Данък върху дивидента за ${godina.year} (%)`}
              aria-invalid={greshkaDividend ? true : undefined}
              value={dividend}
              onChange={(sabitie) => setDividend(sabitie.target.value)}
            />
            {greshkaDividend && <p className="forma__greshka">{greshkaDividend}</p>}
          </>
        )}
        {otSarvara && <p className="forma__greshka" role="alert">{otSarvara}</p>}
      </td>
      <td className="nastr__deystviya">
        <button type="button" onClick={zapazi} disabled={!promeneno || zapis.isPending}>
          {zapis.isPending ? 'Записваме…' : 'Запази'}
        </button>
        {nova ? (
          <button type="button" onClick={otkazhi}>
            Откажи
          </button>
        ) : (
          !godina.isDefault && (
            <button type="button" className="nastr__opasno-but" onClick={iztriy}>
              Изтрий
            </button>
          )
        )}
      </td>
    </tr>
  );
}
