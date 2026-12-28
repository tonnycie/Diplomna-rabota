import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { BANDAL_SASTOYANIYA, sazdayBandal, vzemiBandal, zapishiBandal } from '../api/bandali';
import type { BundleDetail } from '../api/bandali';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  BandalForma,
  PRAZEN_BANDAL,
  kamZayavka,
  otBandal,
  proveriBandala,
} from '../components/BandalForma';
import type { BandalStoynosti } from '../components/BandalForma';
import { PazachNaPromenite } from '../components/PazachNaPromenite';

import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './ChestoKupuvani.css';

/**
 * Страницата на бъндъла (И3–И5): формата вляво, кутията „Публикуване“
 * отдясно. Състоянията са само две (Р218): „Запис като чернова“ /
 * „Публикуване“, а при публикуван — „Обновяване“ и „Върни в чернова“.
 */
export function ChestoKupuvaniForm() {
  const { id } = useParams();
  const navigirai = useNavigate();
  const kesh = useQueryClient();

  const nov = !id;

  const [stoynosti, setStoynosti] = useState<BandalStoynosti>(PRAZEN_BANDAL);
  const [nachalni, setNachalni] = useState<BandalStoynosti>(PRAZEN_BANDAL);
  const [zapisano, setZapisano] = useState(BANDAL_SASTOYANIYA.chernova as string);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);
  const [kamZapisan, setKamZapisan] = useState<string | null>(null);

  const zapis = useQuery({
    queryKey: ['bandali', 'edin', id],
    queryFn: () => vzemiBandal(id ?? ''),
    enabled: !nov,
  });

  useEffect(() => {
    if (zapis.data) {
      const stoynostite = otBandal(zapis.data);

      setStoynosti(stoynostite);
      setNachalni(stoynostite);
      setZapisano(zapis.data.status);
    }
  }, [zapis.data]);

  const promeneno = useMemo(
    () => JSON.stringify(stoynosti) !== JSON.stringify(nachalni),
    [stoynosti, nachalni],
  );

  // Преходът към записания бъндъл, чак когато пазачът няма за какво да пита.
  useEffect(() => {
    if (kamZapisan !== null && !promeneno) {
      setKamZapisan(null);
      navigirai(`/chesto-kupuvani/${kamZapisan}`, { replace: true });
    }
  }, [kamZapisan, promeneno, navigirai]);

  function postavi(promyana: Partial<BandalStoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));

    // Поправеното поле сваля грешката си; при смяна на състава падат и
    // грешките по редовете — номерата им вече сочат другаде.
    setPoPoleta((predishni) => {
      const novi = { ...predishni };

      for (const klyuch of Object.keys(promyana)) {
        delete novi[klyuch];

        if (klyuch === 'items') {
          for (const stoyashta of Object.keys(novi)) {
            if (stoyashta.startsWith('items[')) {
              delete novi[stoyashta];
            }
          }
        }
      }

      return novi;
    });
  }

  const zapazi = useMutation({
    mutationFn: (status: string) => {
      const telo = kamZayavka(stoynosti, status);

      return nov ? sazdayBandal(telo) : zapishiBandal(id ?? '', telo);
    },
    onSuccess: async (rezultat: BundleDetail) => {
      const stoynostite = otBandal(rezultat);

      setProblem(null);
      setPoPoleta({});
      setStoynosti(stoynostite);
      setNachalni(stoynostite);
      setZapisano(rezultat.status);

      // По префикс (Р220): бъндълът се вижда в списъка, в `all` на попъпа и
      // в таба на всеки продукт, който го съдържа.
      await kesh.invalidateQueries({ queryKey: ['bandali'] });
      await kesh.invalidateQueries({ queryKey: ['produkt-bandali'] });

      if (nov) {
        // Не направо оттук: пазачът помни последното рендиране и би спрял
        // прехода, докато `dirty` не е паднало (поуката Д21). Ефектът долу
        // тръгва, щом промяната вече не се брои за незаписана.
        setKamZapisan(rezultat.id);
      }
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Бъндълът го няма — някой го е изтрил междувременно.'));
    },
  });

  /** Проверките преди заявка (Т3): невалидна заявка изобщо не тръгва. */
  function zapishi(status: string) {
    const greshki = proveriBandala(stoynosti);

    if (status === BANDAL_SASTOYANIYA.publikuvan && stoynosti.items.length === 0) {
      greshki.items = 'Публикуваният бъндъл трябва да има поне един продукт.';
    }

    if (Object.keys(greshki).length > 0) {
      setPoPoleta(greshki);
      return;
    }

    setPoPoleta({});
    zapazi.mutate(status);
  }

  if (!nov && zapis.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (!nov && zapis.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(
          zapis.error,
          'Такъв бъндъл няма. Може да е изтрит, докато екранът е бил отворен.',
        )}
      </p>
    );
  }

  const publikuvan = zapisano === BANDAL_SASTOYANIYA.publikuvan;

  return (
    <section className="chk-forma">
      <header className="forma__glava">
        <div>
          <h1 className="forma__zaglavie">{nov ? 'Добави нов' : 'Редактиране на бъндъл'}</h1>
          <p className="forma__opisanie">
            Бъндълът е глобален: закача се към продукти от таба „Често купувани“, а
            промяната тук се отразява на всички тях.
          </p>
        </div>
        {promeneno && <span className="forma__znak">Незаписани промени</span>}
      </header>

      <div className="chk-forma__koloni">
        <BandalForma
          stoynosti={stoynosti}
          onPromyana={postavi}
          poPoleta={poPoleta}
        />

        <aside className="chk-publikuvane" aria-label="Публикуване">
          <h2 className="chk-publikuvane__zaglavie">Публикуване</h2>

          <div className="chk-publikuvane__telo">
            <p className="forma__podskazka">
              Състояние: <strong>{publikuvan ? 'Публикуван' : 'Чернова'}</strong>
            </p>

            {problem && (
              <p className="forma__greshka" role="alert">
                {problem}
              </p>
            )}

            {/* Празен, но в страницата: четецът съобщава промяна в елемент,
                който вече е бил там. */}
            <p className="forma__podskazka chk-publikuvane__uspeh" role="status">
              {zapazi.isSuccess && !promeneno ? 'Записано.' : ''}
            </p>

            {publikuvan ? (
              <>
                <button
                  type="button"
                  className="forma__but forma__but--glaven"
                  disabled={zapazi.isPending}
                  onClick={() => zapishi(BANDAL_SASTOYANIYA.publikuvan)}
                >
                  {zapazi.isPending ? 'Записва…' : 'Обновяване'}
                </button>

                <button
                  type="button"
                  className="chk-publikuvane__vrazka"
                  disabled={zapazi.isPending}
                  onClick={() => zapishi(BANDAL_SASTOYANIYA.chernova)}
                >
                  Върни в чернова
                </button>
              </>
            ) : (
              <>
                <button
                  type="button"
                  className="forma__but"
                  disabled={zapazi.isPending}
                  onClick={() => zapishi(BANDAL_SASTOYANIYA.chernova)}
                >
                  {zapazi.isPending ? 'Записва…' : 'Запис като чернова'}
                </button>

                <button
                  type="button"
                  className="forma__but forma__but--glaven"
                  disabled={zapazi.isPending}
                  onClick={() => zapishi(BANDAL_SASTOYANIYA.publikuvan)}
                >
                  {zapazi.isPending ? 'Записва…' : 'Публикуване'}
                </button>
              </>
            )}
          </div>
        </aside>
      </div>

      <PazachNaPromenite dirty={promeneno} />
    </section>
  );
}
