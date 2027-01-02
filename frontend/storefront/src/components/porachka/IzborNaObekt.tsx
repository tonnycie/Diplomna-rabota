import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';

import type { Office, ShippingOption } from '../../api/dostavka';
import { IzborNaOfis } from './IzborNaOfis';
import { LogoNaKurier } from './LogoNaKurier';
import type { KartovOfis, Kurier } from './kartaNaKuriera';
import {
  KARTI,
  adresNaKartata,
  kurieriNaMetoda,
  otOtvorenataKarta,
  prichinaZaOtkaz,
  procheni,
  sastoyanieNaKartata,
  zaPorachkata,
} from './kartaNaKuriera';

/** Под тази ширина картата е на цял екран в `<dialog>`: вградена, тя хваща пръста. */
const SHIROK = '(min-width: 720px)';

/** Анимацията стои поне толкова, за да не примигва при бърза връзка. */
const NAY_MALKO_MS = 1000;

/** Без `load` толкова време — картата не отговаря. */
const CHAKANE_MS = 10_000;

/**
 * Изборът на офис или автомат (задача „Доставка с карта …“, 5.3, Р314–Р317):
 * куриерът, картата му и резервният списък.
 *
 * Картата се зарежда ЧАК след избора на куриер (Р315): дотогава към Спиди, Еконт
 * и Google не тръгва нищо. Изборът се приема само от отворената рамка и само
 * ако върви с метода; иначе картата остава отворена с причината над нея.
 */
export function IzborNaObekt({
  metod,
  grad,
  kurier,
  otKartata,
  otSpisaka,
  greshka,
  izberiKurier,
  izberiOtKartata,
  izberiOtSpisaka,
  smeniGrada,
}: {
  metod: ShippingOption;
  grad: string;
  kurier: Kurier | null;
  otKartata: KartovOfis | null;
  otSpisaka: string | null;
  greshka?: string;
  izberiKurier: (kurier: Kurier) => void;
  izberiOtKartata: (ofis: KartovOfis | null) => void;
  izberiOtSpisaka: (ofis: Office | null) => void;
  smeniGrada: (stoynost: string) => void;
}) {
  const kurieri = kurieriNaMetoda(metod.carrier);
  const [spisak, setSpisak] = useState(false);

  // Друг куриер или метод — първо неговата карта: списъкът е изходът, когато
  // картата на предишния не е тръгнала, а не избор за всички.
  useEffect(() => {
    setSpisak(false);
  }, [kurier, metod.code]);

  // Един превозвач — изборът е направен. Друг превозвач — остава само списъкът.
  useEffect(() => {
    if (kurieri.length === 1 && kurier !== kurieri[0]) {
      izberiKurier(kurieri[0]!);
    }
  }, [metod.code, metod.carrier]);

  if (kurieri.length === 0) {
    return (
      <div id="por-obekt" tabIndex={-1}>
        <IzborNaOfis
          metod={metod.code}
          grad={grad}
          izbran={otSpisaka}
          greshka={greshka}
          smeniGrada={smeniGrada}
          izberi={izberiOtSpisaka}
        />
      </div>
    );
  }

  const kakvo = metod.code === 'locker' ? 'автомат' : 'офис';

  return (
    <div className="por-obekt" id="por-obekt" tabIndex={-1}>
      <fieldset className="por-kurieri">
        <legend className="por-legenda">
          Куриер{' '}
          <i className="por-f__zvezda" aria-hidden="true">*</i>
          <span className="sr"> (задължително)</span>
        </legend>

        <div className="por-kurieri__izbor">
          {kurieri.map((ime) => (
            <label className="por-kurier" key={ime} htmlFor={`por-kurier-${ime}`}>
              <input
                type="radio"
                name="por-kurier"
                id={`por-kurier-${ime}`}
                checked={kurier === ime}
                onChange={() => izberiKurier(ime)}
              />
              <LogoNaKurier kurier={ime} />
            </label>
          ))}
        </div>
      </fieldset>

      {greshka && (
        <p className="por-f__greshka" role="alert">
          {greshka}
        </p>
      )}

      {kurier !== null && otKartata !== null && (
        <IzbranOfis ofis={otKartata} smeni={() => izberiOtKartata(null)} />
      )}

      {kurier !== null && otKartata === null && otSpisaka === null && !spisak && (
        <Karta
          // Друг куриер или метод е друга карта: старата рамка не бива да остане.
          key={`${kurier}|${metod.code}`}
          kurier={kurier}
          kodNaMetoda={metod.code}
          grad={grad}
          izberi={izberiOtKartata}
          kamSpisaka={() => setSpisak(true)}
        />
      )}

      {kurier !== null && otKartata === null && (
        <p className="por-obekt__spisak-vrazka">
          {spisak ? (
            <button type="button" className="por-vrazka" onClick={() => {
              izberiOtSpisaka(null);
              setSpisak(false);
            }}>
              Обратно към картата на {kurier}
            </button>
          ) : (
            <>
              Не виждаш картата?{' '}
              <button type="button" className="por-vrazka" onClick={() => setSpisak(true)}>
                Избери от списъка
              </button>
            </>
          )}
        </p>
      )}

      {kurier !== null && otKartata === null && (spisak || otSpisaka !== null) && (
        <IzborNaOfis
          metod={metod.code}
          prevozvach={kurier}
          rezerven
          grad={grad}
          izbran={otSpisaka}
          smeniGrada={smeniGrada}
          izberi={izberiOtSpisaka}
        />
      )}

      {kurier === null && (
        <p className="por-ofis__prazno">Избери куриер, за да видиш картата с {kakvo === 'автомат' ? 'автоматите' : 'офисите'} му.</p>
      )}
    </div>
  );
}

/**
 * Картата: анимацията, рамката и отказите. От 720 px нагоре е в секцията, под тях —
 * бутон „Отвори картата“ и `<dialog>` на цял екран.
 */
function Karta({
  kurier,
  kodNaMetoda,
  grad,
  izberi,
  kamSpisaka,
}: {
  kurier: Kurier;
  kodNaMetoda: string;
  grad: string;
  izberi: (ofis: KartovOfis) => void;
  kamSpisaka: () => void;
}) {
  const [shirok, setShirok] = useState(() => window.matchMedia(SHIROK).matches);
  const [otvorena, setOtvorena] = useState(false);

  useEffect(() => {
    const zayavka = window.matchMedia(SHIROK);
    const smyana = () => setShirok(zayavka.matches);

    zayavka.addEventListener('change', smyana);

    return () => zayavka.removeEventListener('change', smyana);
  }, []);

  if (shirok) {
    return <Ramka kurier={kurier} kodNaMetoda={kodNaMetoda} grad={grad} shirok izberi={izberi} kamSpisaka={kamSpisaka} />;
  }

  return (
    <>
      <button type="button" className="por__but por-karta__otvori" onClick={() => setOtvorena(true)}>
        Отвори картата на {kurier}
      </button>

      {otvorena && (
        <KartaNaCyalEkran kurier={kurier} zatvori={() => setOtvorena(false)}>
          <Ramka
            kurier={kurier}
            kodNaMetoda={kodNaMetoda}
            grad={grad}
            shirok={false}
            izberi={(ofis) => {
              setOtvorena(false);
              izberi(ofis);
            }}
            kamSpisaka={() => {
              setOtvorena(false);
              kamSpisaka();
            }}
          />
        </KartaNaCyalEkran>
      )}
    </>
  );
}

function KartaNaCyalEkran({
  kurier,
  zatvori,
  children,
}: {
  kurier: Kurier;
  zatvori: () => void;
  children: ReactNode;
}) {
  const dialog = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialog.current?.showModal();
  }, []);

  return (
    <dialog
      className="por-karta__dialog"
      ref={dialog}
      aria-label={`Картата на ${kurier}`}
      onCancel={(sabitie) => {
        sabitie.preventDefault();
        zatvori();
      }}
    >
      <div className="por-karta__glava">
        <strong>Картата на {kurier}</strong>
        <button type="button" className="por__but" onClick={zatvori}>
          Затвори
        </button>
      </div>
      {children}
    </dialog>
  );
}

/** Рамката с картата, анимацията до нея и съобщенията за отказ. */
function Ramka({
  kurier,
  kodNaMetoda,
  grad,
  shirok,
  izberi,
  kamSpisaka,
}: {
  kurier: Kurier;
  kodNaMetoda: string;
  grad: string;
  shirok: boolean;
  izberi: (ofis: KartovOfis) => void;
  kamSpisaka: () => void;
}) {
  const ramka = useRef<HTMLIFrameElement>(null);
  const [opit, setOpit] = useState(0);
  const [zaredena, setZaredena] = useState(false);
  const [minaloVreme, setMinaloVreme] = useState(false);
  const [bavna, setBavna] = useState(false);
  const [dostapna, setDostapna] = useState<boolean | null>(null);
  const [otkaz, setOtkaz] = useState<string | null>(null);

  // Адресът се съставя веднъж за рамката: смяна на града не бива да презарежда
  // картата, в която клиентът вече търси.
  const [adres] = useState(() =>
    adresNaKartata(kurier, kodNaMetoda, { grad, shirok, proizhodNaMagazina: window.location.origin }));

  useEffect(() => {
    setZaredena(false);
    setMinaloVreme(false);
    setBavna(false);
    setDostapna(null);

    const minimum = window.setTimeout(() => setMinaloVreme(true), NAY_MALKO_MS);
    const kray = window.setTimeout(() => setBavna(true), CHAKANE_MS);

    // Недостъпен куриер пак дава `load` — със страницата за грешка на
    // браузъра. Същият адрес се пита и отделно (`no-cors`, само заглавките):
    // отговор с какъвто и да е код значи, че сървърът е там; мрежова грешка —
    // че картата няма да дойде. Заявката е към същия куриер, след избора му.
    const spri = new AbortController();

    fetch(adres, { method: 'HEAD', mode: 'no-cors', cache: 'no-store', credentials: 'omit', signal: spri.signal })
      .then(
        () => setDostapna(true),
        () => {
          if (!spri.signal.aborted) {
            setDostapna(false);
          }
        },
      );

    return () => {
      window.clearTimeout(minimum);
      window.clearTimeout(kray);
      spri.abort();
    };
  }, [opit, adres]);

  // Съобщението се приема само от адреса на отворения куриер И от тази рамка (5.2).
  useEffect(() => {
    function slushay(sabitie: MessageEvent) {
      if (!otOtvorenataKarta(sabitie, kurier, ramka.current?.contentWindow)) {
        return;
      }

      const ofis = procheni(kurier, sabitie.data);

      // Картата праща и други съобщения (размер, зареждане) — те не са избор.
      if (ofis === null) {
        return;
      }

      const prichina = prichinaZaOtkaz(ofis, kodNaMetoda);

      if (prichina !== null) {
        setOtkaz(prichina);
        return;
      }

      setOtkaz(null);
      izberi(zaPorachkata(ofis));
    }

    window.addEventListener('message', slushay);

    return () => window.removeEventListener('message', slushay);
  }, [kurier, kodNaMetoda, izberi]);

  const sastoyanie = sastoyanieNaKartata({ zaredena, dostapna, minaloVreme, bavna });

  return (
    <div className="por-karta">
      {otkaz !== null && (
        <p className="por-karta__otkaz" role="alert">
          {otkaz}
        </p>
      )}

      {sastoyanie === 'zarezhda' && (
        <div className="por-karta__zarezhda" aria-live="polite">
          <LogoNaKurier kurier={kurier} golyamo />
          <span className="por-karta__liniya" aria-hidden="true" />
          <span>Зареждаме картата на {kurier}…</span>
        </div>
      )}

      {sastoyanie === 'ne-otgovarya' && (
        <div className="por-karta__zarezhda" role="alert">
          <LogoNaKurier kurier={kurier} golyamo />
          <span>Картата не отговаря.</span>
          <span className="por-karta__deystviya">
            <button type="button" className="por__but" onClick={() => setOpit((n) => n + 1)}>
              Опитай пак
            </button>
            <button type="button" className="por__but" onClick={kamSpisaka}>
              Избери от списъка
            </button>
          </span>
        </div>
      )}

      <iframe
        key={opit}
        ref={ramka}
        className={sastoyanie === 'gotova' ? 'por-karta__ramka' : 'por-karta__ramka por-karta__ramka--skrita'}
        title={`Картата на ${kurier} с офисите и автоматите`}
        src={adres}
        style={{ height: shirok ? KARTI[kurier].visochina : undefined }}
        allow="geolocation"
        sandbox="allow-scripts allow-same-origin allow-popups allow-popups-to-escape-sandbox"
        onLoad={() => setZaredena(true)}
      />
    </div>
  );
}

/** Избраният от картата офис — на мястото на рамката; фокусът отива на него. */
function IzbranOfis({ ofis, smeni }: { ofis: KartovOfis; smeni: () => void }) {
  const karta = useRef<HTMLDivElement>(null);

  useEffect(() => {
    karta.current?.focus();
  }, []);

  return (
    <div className="por-izbran" tabIndex={-1} ref={karta} aria-label={`Избран ${ofis.isAutomat ? 'автомат' : 'офис'}`}>
      <LogoNaKurier kurier={ofis.carrier} />
      <div className="por-izbran__b">
        <span className="por-izbran__ime">{ofis.name}</span>
        <span className="por-izbran__red">
          {[ofis.city, ofis.address].filter(Boolean).join(', ')}
        </span>
        {ofis.rabotnoVreme !== null && <span className="por-izbran__red">{ofis.rabotnoVreme}</span>}
      </div>
      <button type="button" className="por__but" onClick={smeni}>
        Смени
      </button>
    </div>
  );
}
