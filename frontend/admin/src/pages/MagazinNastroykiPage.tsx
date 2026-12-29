import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { vzemiNastroykiNaMagazina, zapishiNastroykiNaMagazina } from '../api/magazin';
import type { ShopSettings } from '../api/magazin';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';

import './Nastroyki.css';

/**
 * Търговските настройки (Етап 10, разширени в Етап 11).
 *
 * Числата се пазят като НИЗОВЕ в черновата, не като числа: `<input
 * type="number">` минава през празен низ, докато човекът трие старата
 * стойност, а празното не е нула.
 */
interface Chernova {
  prag: string;
  dds: string;
  chas: string;
  bankaIme: string;
  bankaIban: string;
  bankaBic: string;
  bankaPoluchatel: string;
  googleKategoriya: string;
}

function otNastroyki(nastroyki: ShopSettings): Chernova {
  return {
    prag: String(nastroyki.freeShippingThreshold),
    dds: String(nastroyki.vatRate),
    chas: String(nastroyki.cutOffHour),
    bankaIme: nastroyki.bankName,
    bankaIban: nastroyki.bankIban,
    bankaBic: nastroyki.bankBic,
    bankaPoluchatel: nastroyki.bankHolder,
    googleKategoriya: nastroyki.googleProductCategory,
  };
}

export function MagazinNastroykiPage() {
  const opashka = useQueryClient();

  const { data, isPending, error } = useQuery({
    queryKey: ['magazin-nastroyki'],
    queryFn: vzemiNastroykiNaMagazina,
  });

  const [chernova, setChernova] = useState<Chernova | null>(null);
  const [osnova, setOsnova] = useState('');
  const [problem, setProblem] = useState<string | null>(null);
  const [tab, setTab] = useState('dostavka');

  useEffect(() => {
    if (!data) {
      return;
    }

    const nachalna = otNastroyki(data);

    setChernova(nachalna);
    setOsnova(JSON.stringify(nachalna));
  }, [data]);

  const zapis = useMutation({
    mutationFn: (telo: ShopSettings) => zapishiNastroykiNaMagazina(telo),
    onSuccess: (novi) => {
      const nachalna = otNastroyki(novi);

      setChernova(nachalna);
      setOsnova(JSON.stringify(nachalna));
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['magazin-nastroyki'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  if (isPending || chernova === null) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (error || !data) {
    return <p className="taks-forma__problem" role="alert">{opishiGreshka(error)}</p>;
  }

  function postavi(chast: Partial<Chernova>) {
    setChernova((predi) => (predi === null ? predi : { ...predi, ...chast }));
  }

  const prag = Number(chernova.prag.replace(',', '.'));
  const dds = Number(chernova.dds.replace(',', '.'));
  const chas = Number(chernova.chas);

  const greshkaPrag =
    chernova.prag.trim() === '' || Number.isNaN(prag) || prag < 0
      ? 'Въведи число, нула или по-голямо.'
      : undefined;

  // Ставката е ДЕСЕТИЧНА ДРОБ, не проценти. „20“ вместо „0,20“ е най-честата
  // печатна грешка тук и екранът я хваща, преди сървърът да я отхвърли.
  const greshkaDDS =
    chernova.dds.trim() === '' || Number.isNaN(dds) || dds < 0 || dds >= 1
      ? 'Десетична дроб под единица: 0,20 за двайсет процента.'
      : undefined;

  const greshkaChas =
    !Number.isInteger(chas) || chas < 0 || chas > 23
      ? 'Цяло число от 0 до 23.'
      : undefined;

  const nevalidno =
    greshkaPrag !== undefined || greshkaDDS !== undefined || greshkaChas !== undefined;

  const dirty = JSON.stringify(chernova) !== osnova;

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <FormPage
        title="Магазин"
        description="Числата, които посетителят вижда в количката и на плащането. Пипнати тук, те се сменят навсякъде наведнъж."
        tabs={[
          {
            id: 'dostavka',
            label: 'Доставка и данък',
            content: (
              <>
                <Pole
                  id="prag"
                  label="Праг за безплатна доставка (€)"
                  hint="Нула изключва лентата „остават още … до безплатна доставка“. Отделен праг за конкретен метод се задава в екрана „Доставка и плащане“."
                  error={greshkaPrag}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="number"
                      min={0}
                      step="0.01"
                      inputMode="decimal"
                      value={chernova.prag}
                      onChange={(sabitie) => postavi({ prag: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <Pole
                  id="dds"
                  label="Ставка на ДДС"
                  hint="Десетична дроб, не проценти: 0,20 за двайсет процента. Цените в каталога се въвеждат С включен данък; разбивката се смята обратно."
                  error={greshkaDDS}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="number"
                      min={0}
                      max={0.99}
                      step="0.01"
                      inputMode="decimal"
                      value={chernova.dds}
                      onChange={(sabitie) => postavi({ dds: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <Pole
                  id="chas"
                  label="Час на приключване"
                  hint="След този час поръчката тръгва на следващия работен ден. 16 значи „до 15:59 включително тръгва днес“."
                  error={greshkaChas}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="number"
                      min={0}
                      max={23}
                      step={1}
                      value={chernova.chas}
                      onChange={(sabitie) => postavi({ chas: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <p className="forma__podskazka">
                  Прагът се сравнява с междинната сума <strong>с включено ДДС</strong>,
                  както цените в целия магазин. Сума точно на прага брои за
                  достигнат праг.
                </p>
              </>
            ),
          },
          {
            id: 'banka',
            label: 'Банкови данни',
            content: (
              <>
                <p className="forma__podskazka" style={{ marginTop: 0 }}>
                  Пращат се автоматично с писмото при избран банков превод.
                  Поръчката се приема веднага, но тръгва след постъпване на
                  сумата — и това е казано на клиента преди натискането.
                </p>

                <Pole id="b-ime" label="Банка">
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      value={chernova.bankaIme}
                      onChange={(sabitie) => postavi({ bankaIme: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <Pole
                  id="b-iban"
                  label="IBAN"
                  hint="Интервалите се махат при записа: банковият софтуер ги иска слети."
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      value={chernova.bankaIban}
                      onChange={(sabitie) => postavi({ bankaIban: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <Pole id="b-bic" label="BIC">
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      value={chernova.bankaBic}
                      onChange={(sabitie) => postavi({ bankaBic: sabitie.target.value })}
                    />
                  )}
                </Pole>

                <Pole id="b-poluchatel" label="Получател">
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      value={chernova.bankaPoluchatel}
                      onChange={(sabitie) => postavi({ bankaPoluchatel: sabitie.target.value })}
                    />
                  )}
                </Pole>
              </>
            ),
          },
          {
            id: 'fidove',
            label: 'Фидове',
            content: (
              <>
                <p className="forma__podskazka" style={{ marginTop: 0 }}>
                  Настройките на самите фидове са в „Продукти“ → „Експортиране“ →
                  „Динамични фидове“.
                </p>

                <Pole
                  id="f-google-kategoriya"
                  label="Google категория на магазина"
                  hint="Една обща стойност за google_product_category — ид или път от таксономията на Google, напр. „Office Supplies > Writing & Drawing Instruments“. Празно значи, че атрибутът не се праща."
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      value={chernova.googleKategoriya}
                      onChange={(sabitie) => postavi({ googleKategoriya: sabitie.target.value })}
                    />
                  )}
                </Pole>
              </>
            ),
          },
        ]}
        activeTab={tab}
        onTabChange={setTab}
        dirty={dirty}
        saving={zapis.isPending}
        onSave={() => {
          if (nevalidno || chernova === null) {
            return;
          }

          zapis.mutate({
            freeShippingThreshold: prag,
            vatRate: dds,
            cutOffHour: chas,
            bankName: chernova.bankaIme,
            bankIban: chernova.bankaIban,
            bankBic: chernova.bankaBic,
            bankHolder: chernova.bankaPoluchatel,
            googleProductCategory: chernova.googleKategoriya,
          });
        }}
        onCancel={() => {
          setChernova(otNastroyki(data));
          setProblem(null);
        }}
      />
    </>
  );
}
