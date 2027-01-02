import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { vzemiNastroykiNaMagazina, zapishiNastroykiNaMagazina } from '../api/magazin';
import type { ShopSettings } from '../api/magazin';
import { Pole } from '../components/Pole';
import { FormPage } from '../components/templates/FormPage';
import {
  greshkiNaNastroykite,
  nastroykiVPoleta,
  nastroykiZaZapis,
} from '../dostavkaNastroykiVPole';

import './Nastroyki.css';

/**
 * Търговските настройки (Етап 10, разширени в Етап 11 и в задача „Доставка“).
 *
 * Числата се пазят като НИЗОВЕ в черновата и полетата са текстови: `<input
 * type="number">` пускаше „1e3“ като 1000, а запетаята — като празно (НП5).
 * Проверката е същата като на сървъра (`dostavkaNastroykiVPole.ts`).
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
    ...nastroykiVPoleta(nastroyki),
    bankaIme: nastroyki.bankName,
    bankaIban: nastroyki.bankIban,
    bankaBic: nastroyki.bankBic,
    bankaPoluchatel: nastroyki.bankHolder,
    googleKategoriya: nastroyki.googleProductCategory,
  };
}

/** Кодовете на сървъра за трите полета — съобщението отива до своето поле. */
function poleNaOtkaza(greshka: unknown): Record<string, string> {
  if (!(greshka instanceof ApiError) || !greshka.code) {
    return {};
  }

  if (greshka.code.startsWith('shop.threshold_')) {
    return { freeShippingThreshold: greshka.message };
  }

  if (greshka.code === 'shop.invalid_vat_rate') {
    return { vatRate: greshka.message };
  }

  return greshka.code === 'shop.invalid_cutoff_hour' ? { cutOffHour: greshka.message } : {};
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

  // Грешките се показват след първия опит за запис или след напускане на
  // полето — червено под поле, което човекът още пише, е шум.
  const [pokazhi, setPokazhi] = useState(false);
  const [otSarvara, setOtSarvara] = useState<Record<string, string>>({});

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
      setOtSarvara({});
      setPokazhi(false);
      void opashka.invalidateQueries({ queryKey: ['magazin-nastroyki'] });
    },
    onError: (greshka) => {
      const poPoleta = { ...greshkiPoPoleta(greshka), ...poleNaOtkaza(greshka) };

      setOtSarvara(poPoleta);
      setProblem(opishiGreshka(greshka));

      // Отказът за поле от „Доставка и данък“ отваря таба: иначе съобщението
      // стои над друг таб и човекът не вижда кое поле.
      if (poPoleta.freeShippingThreshold || poPoleta.vatRate || poPoleta.cutOffHour) {
        setTab('dostavka');
      }
    },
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

  // Ставката е ДЕСЕТИЧНА ДРОБ, не проценти. „20“ вместо „0,20“ е най-честата
  // печатна грешка тук и екранът я хваща, преди сървърът да я отхвърли.
  const proverka = greshkiNaNastroykite(chernova);

  const greshkaPrag = (pokazhi ? proverka.prag : undefined) ?? otSarvara.freeShippingThreshold;
  const greshkaDDS = (pokazhi ? proverka.dds : undefined) ?? otSarvara.vatRate;
  const greshkaChas = (pokazhi ? proverka.chas : undefined) ?? otSarvara.cutOffHour;

  const greshkiVDostavkata = Object.keys(proverka).length;
  const nevalidno = greshkiVDostavkata > 0;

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
            errors: pokazhi ? greshkiVDostavkata : undefined,
            content: (
              <>
                <Pole
                  id="prag"
                  label="Праг за безплатна доставка (€)"
                  hint="От 0 до 10 000 €. Нула изключва лентата „остават още … до безплатна доставка“ и надписа в горната лента. Отделен праг за конкретен метод се задава в екрана „Доставка и плащане“."
                  error={greshkaPrag}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="text"
                      inputMode="decimal"
                      autoComplete="off"
                      value={chernova.prag}
                      onChange={(sabitie) => postavi({ prag: sabitie.target.value })}
                      onBlur={() => setPokazhi(true)}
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
                      type="text"
                      inputMode="decimal"
                      autoComplete="off"
                      value={chernova.dds}
                      onChange={(sabitie) => postavi({ dds: sabitie.target.value })}
                      onBlur={() => setPokazhi(true)}
                    />
                  )}
                </Pole>

                <Pole
                  id="chas"
                  label="Час на приключване"
                  hint="По българско време. След този час поръчката тръгва на следващия работен ден. 16 значи „до 15:59 включително тръгва днес“."
                  error={greshkaChas}
                >
                  {(pole) => (
                    <input
                      {...pole}
                      className="forma__vhod"
                      type="text"
                      inputMode="numeric"
                      autoComplete="off"
                      value={chernova.chas}
                      onChange={(sabitie) => postavi({ chas: sabitie.target.value })}
                      onBlur={() => setPokazhi(true)}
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
          setPokazhi(true);
          setOtSarvara({});

          if (nevalidno) {
            // „Запази“ с грешка в друг таб не мълчи (НП5): отваря таба с
            // грешката и слага фокуса на първото грешно поле.
            setTab('dostavka');

            const parvo = (['prag', 'dds', 'chas'] as const).find((pole) => proverka[pole]);

            window.setTimeout(() => document.getElementById(parvo ?? 'prag')?.focus(), 0);

            return;
          }

          zapis.mutate({
            ...nastroykiZaZapis(chernova),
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
          setOtSarvara({});
          setPokazhi(false);
        }}
      />
    </>
  );
}
