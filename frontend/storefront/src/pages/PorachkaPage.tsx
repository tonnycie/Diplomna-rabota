import { useEffect, useMemo, useRef, useState } from 'react';

import type { Adres } from '../adres';
import { ApiError } from '../api/client';
import type { Office } from '../api/dostavka';
import { useOpciiIOtkaz } from '../api/dostavka';
import type { CouponPreview, CreateOrderRequest } from '../api/porachka';
import { kazhiGreshka, novKlyuch, proveriKupon, sazdayPorachka } from '../api/porachka';
import type { Adres as ZapazenAdres } from '../api/profil';
import { useVhodat } from '../auth/Vhodat';
import { useKolichkata } from '../kolichka/Kolichkata';
import { Vrazka } from '../navigaciya';
import { DostavkaSekciya } from '../components/porachka/DostavkaSekciya';
import { KontaktSekciya } from '../components/porachka/KontaktSekciya';
import { PlashtaneSekciya } from '../components/porachka/PlashtaneSekciya';
import { Rezyume } from '../components/porachka/Rezyume';
import { IMENA, PRAZNA, REDAT, proveri, proveriPole, vazmozhnoLiE } from '../components/porachka/pravila';
import type { KartovOfis, Kurier } from '../components/porachka/kartaNaKuriera';
import type { Formata, Greshki, Pole } from '../components/porachka/pravila';

import './Porachka.css';

/**
 * Checkout екранът — `/poracha` (Етап 12).
 *
 * Най-скъпият екран в магазина: средното изоставяне е 70,22% (Baymard), а
 * водещите причини се решават всичките тук.
 *
 * Едно правило държи целия файл: **на този екран не се появява нито едно ново
 * число.** Същата междинна сума като в количката, същата цена за доставка,
 * същата дата като на продуктовата страница. Разходите, появили се късно, са
 * водещата причина за изоставяне (около 40%) — затова сметки тук НЕ се правят:
 * екранът показва числата от `/api/checkout/options` и нищо свое.
 */
/**
 * Отказите, след които числата на екрана вече не са верни (НВ1): количката,
 * опциите и купонът се четат наново, а второто натискане минава с новите.
 */
const OPRESNYAVAT = new Set([
  'order.price_changed',
  'checkout.shipping_not_found',
  'checkout.payment_not_found',
]);

/**
 * Изчистен избор на офис — при смяна на метода, на куриера и при запазен адрес
 * (Н1, НВ4): и от списъка, и от картата.
 */
const BEZ_OFIS = {
  courierOfficeId: null,
  officeLabel: '',
  officeIsAutomat: false,
  ofisOtKartata: null,
} as const;

export function PorachkaPage({ adres }: { adres: Adres }) {
  const { kolichka, zarezhda, opresni, versiya } = useKolichkata();
  const { potrebitel } = useVhodat();

  // Опциите се опресняват при всяка промяна на количката: цената на доставката
  // зависи от сумата (прагът), а сумата се мени, докато човекът е на екрана —
  // в друг таб или при изчерпана наличност. `versiya` ги чете наново и след
  // отказ: сменена цена на доставката не сменя междинната сума.
  const { opcii, otkaz: otkazNaOpciite } = useOpciiIOtkaz(`${kolichka.subtotal}|${versiya}`);

  const [formata, setFormata] = useState<Formata>(PRAZNA);
  const [greshki, setGreshki] = useState<Greshki>({});
  const [obshtaGreshka, setObshtaGreshka] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  const [izbranAdres, setIzbranAdres] = useState<string | null>(null);

  const [kod, setKod] = useState('');
  const [kupon, setKupon] = useState<CouponPreview | null>(null);
  const [proveryava, setProveryava] = useState(false);

  // Ключът се съставя ВЕДНЪЖ за живота на екрана, не при всяко натискане
  // (Р137). Нов ключ при всеки опит би правил нова поръчка при всяко
  // презареждане — точно което ключът трябва да спре.
  const klyuch = useMemo(() => novKlyuch(), []);

  const obobshtenie = useRef<HTMLDivElement>(null);

  const metod = opcii?.shipping.find((red) => red.code === formata.shippingCode) ?? null;

  // Подразбиращите се избори идват от сървъра, не от кода: първият метод в
  // подредбата на търговеца и първият съвместим начин на плащане. Същото при
  // ново четене: изчезнал метод или начин се заменя с първия възможен, а
  // попълненото от клиента остава. Новият метод чисти офиса — той е на стария.
  useEffect(() => {
    if (opcii === null) {
      return;
    }

    setFormata((predishna) => {
      const dostavka = opcii.shipping.some((red) => red.code === predishna.shippingCode)
        ? predishna.shippingCode
        : opcii.shipping[0]?.code ?? '';

      const smenen = dostavka !== predishna.shippingCode;
      const kamAvtomat = smenen ? false : predishna.officeIsAutomat;

      const sega = opcii.payment.find((red) => red.code === predishna.paymentCode);

      const plashtane = sega !== undefined
        && vazmozhnoLiE(sega.incompatibleWith, dostavka, sega.code, kamAvtomat)
        ? sega.code
        : opcii.payment.find((red) =>
          vazmozhnoLiE(red.incompatibleWith, dostavka, red.code, kamAvtomat))?.code ?? '';

      if (!smenen && plashtane === predishna.paymentCode) {
        return predishna;
      }

      return {
        ...predishna,
        shippingCode: dostavka,
        paymentCode: plashtane,
        ...(smenen ? { ...BEZ_OFIS, kurier: null } : {}),
      };
    });

    // Купонът се проверява наново с новите числа: отстъпката и прагът зависят
    // от междинната сума и от цената на доставката (Р132).
    if (kupon?.applies === true) {
      const kod = kupon.code;
      const dostavka = opcii.shipping.some((red) => red.code === formata.shippingCode)
        ? formata.shippingCode
        : opcii.shipping[0]?.code ?? '';

      void (async () => {
        try {
          setKupon(await proveriKupon(kod, dostavka));
        } catch {
          setKupon(null);
        }
      })();
    }
    // Само при нови опции: купонът и формата са от същото рендиране.
  }, [opcii]);

  // Влезлият клиент не въвежда наново онова, което профилът му вече знае.
  useEffect(() => {
    if (potrebitel === null) {
      return;
    }

    setFormata((predishna) => ({
      ...predishna,
      email: predishna.email === '' ? potrebitel.email : predishna.email,
      customerName:
        predishna.customerName === ''
          ? [potrebitel.firstName, potrebitel.lastName].filter(Boolean).join(' ')
          : predishna.customerName,
    }));
  }, [potrebitel]);

  if (zarezhda) {
    return (
      <main className="wrap por" id="sadarzhanie">
        <p className="por__sastoyanie">Зарежда се.</p>
      </main>
    );
  }

  if (kolichka.items.length === 0) {
    // Празната количка на този екран не е грешка, а недоразумение: човек е
    // стигнал дотук по стар линк или е изпразнил количката в друг таб.
    return (
      <main className="wrap por" id="sadarzhanie">
        <h1 className="por__h1">Доставка и плащане</h1>

        <div className="por__prazna">
          <p>Количката е празна, няма какво да се поръча.</p>

          <Vrazka adres={adres} kam="/" className="por__but por__but--glaven">
            Към каталога
          </Vrazka>
        </div>
      </main>
    );
  }

  // Сумата, която влиза в заявката, е същата, която стои в бутона, и е от
  // сървъра (Р246). Р96: ако сървърът смята друго, поръчката се отказва — а не
  // минава тихо по стара цена.
  const suma = kupon?.applies === true
    ? kupon.total
    : metod?.total ?? kolichka.subtotal;

  return (
    <main className="wrap por" id="sadarzhanie">
      <h1 className="por__h1">Доставка и плащане</h1>

      {obshtaGreshka !== null && (
        <div className="por__obshta" role="alert">
          {obshtaGreshka}
        </div>
      )}

      {/* Обобщението на грешките е НАД формата, с връзки към полетата (Р135).
          Фокусът отива на него при неуспешно изпращане — иначе човек на дъното
          на дълга форма не разбира защо нищо не стана. */}
      {Object.keys(greshki).length > 0 && (
        <div className="por__obobshtenie" role="alert" tabIndex={-1} ref={obobshtenie}>
          <p className="por__obobshtenie-t">
            {Object.keys(greshki).length === 1
              ? 'Едно поле иска внимание:'
              : `${Object.keys(greshki).length} полета искат внимание:`}
          </p>

          <ul>
            {REDAT.filter((pole) => greshki[pole]).map((pole) => (
              <li key={pole}>
                <a
                  href={`#${idNaPoleto(pole)}`}
                  onClick={(sabitie) => {
                    sabitie.preventDefault();
                    fokusirai(pole);
                  }}
                >
                  {IMENA[pole]}
                </a>
                {' — '}
                {greshki[pole]}
              </li>
            ))}
          </ul>
        </div>
      )}

      <form className="por__grid" onSubmit={izprati} noValidate>
        <div className="por__kolona">
          <KontaktSekciya
            formata={formata}
            greshki={greshki}
            promeni={promeni}
            napusna={napusna}
            vlyazal={potrebitel !== null}
            adres={adres}
          />

          {opcii === null ? (
            otkazNaOpciite !== null ? (
              // Отказът на сървъра, не „зареждат се“ завинаги (НВ2): без нито
              // един включен метод клиентът трябва да научи, че не може да поръча.
              <p className="por__obshta" role="alert">{otkazNaOpciite}</p>
            ) : (
              <p className="por__sastoyanie">Опциите за доставка се зареждат.</p>
            )
          ) : (
            <>
              <DostavkaSekciya
                formata={formata}
                greshki={greshki}
                metodi={opcii.shipping}
                promeni={promeni}
                napusna={napusna}
                smeniMetod={smeniMetod}
                izberiOfis={izberiOfis}
                izberiKurier={izberiKurier}
                izberiOtKartata={izberiOtKartata}
                vlyazal={potrebitel !== null}
                izbranAdres={izbranAdres}
                izberiAdres={izberiAdres}
                drugAdres={() => setIzbranAdres(null)}
              />

              <PlashtaneSekciya
                formata={formata}
                greshki={greshki}
                nachini={opcii.payment}
                promeni={promeni}
                napusna={napusna}
                smeniNachin={(kod) => promeni('paymentCode', kod)}
                smeniFaktura={(iska) =>
                  setFormata((predishna) => ({ ...predishna, wantsInvoice: iska }))
                }
              />
            </>
          )}
        </div>

        <Rezyume
          kolichka={kolichka}
          metod={metod}
          kupon={kupon}
          kod={kod}
          proveryava={proveryava}
          priet={formata.acceptedTerms}
          prashta={prashta}
          greshkaNaSaglasieto={greshki.acceptedTerms}
          adres={adres}
          stavkaDds={opcii?.vat.rate ?? 0}
          smeniKoda={(stoynost) => {
            setKod(stoynost);

            // Промяната на кода изхвърля стария отговор: „Няма такъв код“ до
            // поле, което вече пише друго, е съобщение за нещо отминало.
            setKupon((predishen) => (predishen?.applies === true ? predishen : null));
          }}
          proveriKoda={() => void proveriKoda()}
          mahniKupona={() => {
            setKupon(null);
            setKod('');
          }}
          smeniSaglasieto={(priet) => {
            setFormata((predishna) => ({ ...predishna, acceptedTerms: priet }));

            if (priet) {
              setGreshki((predishni) => {
                const sled = { ...predishni };
                delete sled.acceptedTerms;

                return sled;
              });
            }
          }}
        />
      </form>
    </main>
  );

  // --- Действия ------------------------------------------------------------

  function promeni(pole: Pole, stoynost: string) {
    setFormata((predishna) => ({ ...predishna, [pole]: stoynost }));

    // Поправката чисти грешката веднага, без да чака напускане: червено под
    // поле, което вече е поправено, кара човека да го поправя пак.
    setGreshki((predishni) => {
      if (!predishni[pole]) {
        return predishni;
      }

      const sled = { ...predishni };
      delete sled[pole];

      return sled;
    });
  }

  function napusna(pole: Pole) {
    const greshka = proveriPole(pole, formata, metod);

    setGreshki((predishni) => {
      if (greshka === null) {
        const sled = { ...predishni };
        delete sled[pole];

        return sled;
      }

      return { ...predishni, [pole]: greshka };
    });
  }

  function smeniMetod(kodNaMetoda: string) {
    setFormata((predishna) => {
      // Смяната на метода ВИНАГИ чисти избрания офис (Н1): офисът е на
      // стария метод, а оставен, той тръгваше и с поръчка до адрес. Куриерът —
      // също: новият метод може да е само на единия.
      const nov: Formata = { ...predishna, shippingCode: kodNaMetoda, ...BEZ_OFIS, kurier: null };

      // Смяната на доставката може да направи избраното плащане невъзможно
      // (Р117). Тогава се премества на първото възможно — мълчаливо
      // оставената невъзможна двойка би се спънала чак на сървъра.
      const sega = opcii?.payment.find((red) => red.code === predishna.paymentCode);

      if (sega !== undefined && !vazmozhnoLiE(sega.incompatibleWith, kodNaMetoda)) {
        nov.paymentCode =
          opcii?.payment.find((red) => vazmozhnoLiE(red.incompatibleWith, kodNaMetoda))?.code
          ?? '';
      }

      return nov;
    });

    setGreshki((predishni) => {
      const sled = { ...predishni };
      delete sled.shippingCode;
      delete sled.courierOfficeId;
      delete sled.street;
      delete sled.city;

      return sled;
    });

    // Купонът се проверява наново: цената на доставката се мени, а с нея и
    // дали отстъпката събаря прага (Р132). Стар отговор до нова доставка
    // показва число, което вече не е вярно.
    if (kupon?.applies === true) {
      void (async () => {
        try {
          setKupon(await proveriKupon(kupon.code, kodNaMetoda));
        } catch {
          setKupon(null);
        }
      })();
    }
  }

  /**
   * Избран запазен адрес — формата се попълва от профила (състояние D).
   *
   * Попълва се СЛЕД избора, не при зареждането: тихото попълване при
   * отваряне би изтрило вече написаното, ако профилът се зареди секунда
   * по-късно от първата буква.
   *
   * Грешките по попълнените полета падат наведнъж: ако човек е натиснал
   * „Поръчай“ и после е избрал адрес, червеното под полетата вече не важи.
   */
  function izberiAdres(zapazen: ZapazenAdres) {
    setIzbranAdres(zapazen.id);

    // Изборът на адрес чисти и офиса (НВ4): градът става друг, а офисът в
    // стария град оставаше избран невидимо и поръчката тръгваше натам.
    setFormata((predishna) => ({
      ...predishna,
      customerName: zapazen.recipientName,
      phone: zapazen.phone,
      city: zapazen.city,
      street: [zapazen.line1, zapazen.line2].filter(Boolean).join(', '),
      postalCode: zapazen.postalCode,
      ...BEZ_OFIS,
    }));

    setGreshki((predishni) => {
      const sled = { ...predishni };

      delete sled.customerName;
      delete sled.phone;
      delete sled.city;
      delete sled.street;

      return sled;
    });
  }

  /** Друг куриер е друга карта: изборът дотук се чисти (Н1). */
  function izberiKurier(kurier: Kurier) {
    setFormata((predishna) =>
      predishna.kurier === kurier ? predishna : { ...predishna, ...BEZ_OFIS, kurier });
  }

  /** Офисът от картата (Р316); `null` — „Смени“, картата се отваря пак. */
  function izberiOtKartata(ofis: KartovOfis | null) {
    setFormata((predishna) => {
      const kamAvtomat = ofis?.isAutomat === true;
      const nov: Formata = {
        ...predishna,
        courierOfficeId: null,
        officeLabel: ofis === null ? '' : `${ofis.carrier} ${ofis.name}`,
        officeIsAutomat: kamAvtomat,
        ofisOtKartata: ofis,
      };

      return prenesiPlashtaneto(predishna, nov, kamAvtomat);
    });

    if (ofis !== null) {
      setGreshki((predishni) => {
        const sled = { ...predishni };
        delete sled.courierOfficeId;

        return sled;
      });
    }
  }

  /**
   * Автомат при наложен платеж: плащането се мести на първото възможно, както
   * при смяна на метода (Р241) — автоматът не приема пари.
   */
  function prenesiPlashtaneto(predishna: Formata, nov: Formata, kamAvtomat: boolean): Formata {
    if (!vazmozhnoLiE([], predishna.shippingCode, predishna.paymentCode, kamAvtomat)) {
      nov.paymentCode = opcii?.payment.find((red) =>
        vazmozhnoLiE(red.incompatibleWith, predishna.shippingCode, red.code, kamAvtomat))?.code
        ?? '';
    }

    return nov;
  }

  function izberiOfis(ofis: Office | null) {
    setFormata((predishna) => {
      const kamAvtomat = ofis?.isAutomat === true;
      const nov: Formata = {
        ...predishna,
        courierOfficeId: ofis?.id ?? null,
        officeLabel: ofis === null ? '' : `${ofis.name} — ${ofis.address}`,
        officeIsAutomat: kamAvtomat,
        ofisOtKartata: null,
      };

      // Автомат при наложен платеж: плащането се мести на първото възможно,
      // както при смяна на метода (Р241) — автоматът не приема пари.
      if (!vazmozhnoLiE([], predishna.shippingCode, predishna.paymentCode, kamAvtomat)) {
        nov.paymentCode = opcii?.payment.find((red) =>
          vazmozhnoLiE(red.incompatibleWith, predishna.shippingCode, red.code, kamAvtomat))?.code
          ?? '';
      }

      return nov;
    });

    if (ofis !== null) {
      setGreshki((predishni) => {
        const sled = { ...predishni };
        delete sled.courierOfficeId;

        return sled;
      });
    }
  }

  /**
   * Проверка на кода срещу ТЕКУЩАТА количка — без да се записва нищо.
   *
   * Сървърът го проверява пак при поръчване (Р134): код, валидиран само при
   * въвеждане, изтича между двете, ако клиентът се забави.
   */
  async function proveriKoda() {
    const podryazan = kod.trim();

    if (podryazan === '' || proveryava) {
      return;
    }

    setProveryava(true);

    try {
      setKupon(await proveriKupon(podryazan, formata.shippingCode));
    } catch (greshka) {
      setKupon({
        applies: false,
        code: podryazan,
        discount: 0,
        discountLeva: 0,
        subtotal: kolichka.subtotal,
        shippingCost: metod?.price ?? 0,
        total: suma,
        totalLeva: kolichka.subtotalLeva,
        thresholdLost: false,
        vatAmount: metod?.vatAmount ?? 0,
        errorCode: greshka instanceof ApiError ? greshka.code ?? '' : '',
        message:
          greshka instanceof ApiError
            ? kazhiGreshka(greshka.code, greshka.message)
            : 'Кодът не можа да се провери. Опитай пак.',
      });
    } finally {
      setProveryava(false);
    }
  }

  async function izprati(sabitie: React.FormEvent) {
    sabitie.preventDefault();

    if (prashta) {
      return;
    }

    setObshtaGreshka(null);

    const namereni = proveri(formata, metod);

    setGreshki(namereni);

    if (Object.keys(namereni).length > 0) {
      // Фокусът отива на обобщението, после човек избира откъде да започне.
      // Скок направо на първото поле би отвел надолу, без да каже колко още
      // има.
      window.setTimeout(() => obobshtenie.current?.focus(), 0);

      return;
    }

    setPrashta(true);

    try {
      const zayavka: CreateOrderRequest = {
        idempotencyKey: klyuch,
        email: formata.email.trim(),
        phone: formata.phone.trim(),
        customerName: formata.customerName.trim(),
        shippingCode: formata.shippingCode,
        // Офисът тръгва само с метод, който го иска (Р247); сървърът пак го
        // пренебрегва иначе, но заявката казва онова, което клиентът е избрал.
        courierOfficeId: metod?.requiresOffice === true && formata.ofisOtKartata === null
          ? formata.courierOfficeId
          : null,
        carrierOffice: metod?.requiresOffice === true && formata.ofisOtKartata !== null
          ? {
              carrier: formata.ofisOtKartata.carrier,
              code: formata.ofisOtKartata.code,
              name: formata.ofisOtKartata.name,
              isAutomat: formata.ofisOtKartata.isAutomat,
              city: formata.ofisOtKartata.city,
              address: formata.ofisOtKartata.address,
            }
          : null,
        city: prazno(formata.city),
        street: prazno(formata.street),
        postalCode: prazno(formata.postalCode),
        note: prazno(formata.note),
        paymentCode: formata.paymentCode,
        couponCode: kupon?.applies === true ? kupon.code : null,
        wantsInvoice: formata.wantsInvoice,
        companyName: prazno(formata.companyName),
        vatNumber: prazno(formata.vatNumber),
        companyDetails: prazno(formata.companyDetails),
        acceptedTerms: formata.acceptedTerms,
        expectedTotal: suma,
      };

      const sazdadena = await sazdayPorachka(zayavka);

      adres.idi(
        `/porachka/${encodeURIComponent(sazdadena.number)}`
        + `?token=${encodeURIComponent(sazdadena.token)}`,
      );
    } catch (greshka) {
      // Нищо въведено не се губи (Р136). Формата остава както е, грешката е
      // отгоре и човекът може да избере друг начин на плащане.
      if (greshka instanceof ApiError) {
        setObshtaGreshka(kazhiGreshka(greshka.code, greshka.message));

        // Числата на екрана вече не са верни (НВ1): количката, опциите и
        // купонът се четат наново, за да мине второто натискане.
        if (greshka.code !== undefined && OPRESNYAVAT.has(greshka.code)) {
          await opresni();
        }
      } else {
        setObshtaGreshka('Нещо се обърка. Опитай пак или ни се обади.');
      }

      window.scrollTo({ top: 0, behavior: 'smooth' });
    } finally {
      setPrashta(false);
    }
  }
}

function prazno(stoynost: string): string | null {
  const podryazan = stoynost.trim();

  return podryazan === '' ? null : podryazan;
}

/** Ид-то на полето в разметката — за връзките в обобщението. */
function idNaPoleto(pole: Pole): string {
  const karta: Partial<Record<Pole, string>> = {
    email: 'por-email',
    phone: 'por-tel',
    customerName: 'por-ime',
    city: 'por-grad',
    street: 'por-ulica',
    postalCode: 'por-kod',
    courierOfficeId: 'por-obekt',
    companyName: 'por-firma',
    vatNumber: 'por-eik',
    acceptedTerms: 'por-usloviya',
  };

  return karta[pole] ?? 'sadarzhanie';
}

function fokusirai(pole: Pole) {
  const element = document.getElementById(idNaPoleto(pole));

  element?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  element?.focus({ preventScroll: true });
}
