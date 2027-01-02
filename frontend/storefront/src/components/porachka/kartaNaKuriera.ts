/**
 * Картите на куриерите в чекаута (задача „Доставка с карта …“, 5.1–5.2, Р314–Р317).
 *
 * Чисти функции: адресът на картата, четенето на избора от `postMessage` и
 * причината за отказ. Проверени са със скрипт извън хранилището — с истинските
 * отговори на двете карти (02.01.2027) и със счупени данни.
 */

export type Kurier = 'Спиди' | 'Еконт';

export const SPIDI: Kurier = 'Спиди';
export const EKONT: Kurier = 'Еконт';

/** Адресите на картите. Произходът е и проверката на `event.origin` — точно той. */
export const KARTI: Record<Kurier, { adres: string; proizhod: string; visochina: number }> = {
  // 480 px стигат на Спиди: списъкът е до картата.
  Спиди: {
    adres: 'https://services.speedy.bg/office_locator_widget_v3/office_locator.php',
    proizhod: 'https://services.speedy.bg',
    visochina: 480,
  },

  // Еконт при около 700 px ширина минава на телефонния си вид, а при 480 px
  // височина в него се вижда само един офис.
  Еконт: {
    adres: 'https://officelocator.econt.com/',
    proizhod: 'https://officelocator.econt.com',
    visochina: 640,
  },
};

/** Офисът, избран от картата — стойностите, с които поръчката тръгва (Р316). */
export interface KartovOfis {
  carrier: Kurier;
  code: string;
  name: string;
  isAutomat: boolean;
  city: string;
  address: string;

  /** „Делнични 08:00–21:30 · събота 08:00–13:00“; Еконт не го дава — тогава `null`. */
  rabotnoVreme: string | null;
}

/** Прочетеното от картата заедно с онова, по което изборът може да се откаже. */
export interface ProchetenOfis extends KartovOfis {
  vBalgariya: boolean;

  /** Гише или автомат, което приема пратки — не мобилен офис, не „drive“. */
  priemaPratki: boolean;
}

/**
 * Кои куриери предлага методът: с превозвач „Спиди“ или „Еконт“ — само него;
 * без превозвач — двата; с друг превозвач — нито един (остава само списъкът).
 */
export function kurieriNaMetoda(prevozvach: string | null | undefined): Kurier[] {
  const ime = prevozvach?.trim() ?? '';

  if (ime === '') {
    return [SPIDI, EKONT];
  }

  return ime === SPIDI || ime === EKONT ? [ime] : [];
}

/**
 * Адресът на картата за метода. Град не се подава на Спиди: `siteName` не мести
 * картата, а клиентът търси в нея. На Еконт — ако вече е написан.
 */
export function adresNaKartata(
  kurier: Kurier,
  kodNaMetoda: string,
  { grad, shirok, proizhodNaMagazina }: { grad: string; shirok: boolean; proizhodNaMagazina: string },
): string {
  const parametri = new URLSearchParams();

  if (kurier === SPIDI) {
    parametri.set('lang', 'bg');
    parametri.set('officeType', kodNaMetoda === 'office' ? 'OFFICE' : kodNaMetoda === 'locker' ? 'APT' : 'ALL');
    parametri.set('pickUp', '1');
    parametri.set('showOfficesList', shirok ? '1' : '0');
    parametri.set('mapControl', '0');

    // Без надписа бутон за избор може да няма.
    parametri.set('selectOfficeButtonCaption', 'Избери');

    return `${KARTI.Спиди.adres}?${parametri.toString()}`;
  }

  // Без `shopUrl` бутонът „Избери офис“ на Еконт не прави нищо.
  parametri.set('shopUrl', proizhodNaMagazina);

  if (kodNaMetoda === 'office') {
    parametri.set('officeType', 'office');
    parametri.set('filterOut', 'ekontomat,mobileOffice,drive');
  } else if (kodNaMetoda === 'locker') {
    parametri.set('officeType', 'aps');
    parametri.set('filterOut', 'office,mobileOffice,drive');
  } else {
    parametri.set('filterOut', 'mobileOffice,drive');
  }

  if (grad.trim() !== '') {
    parametri.set('city', grad.trim());
  }

  parametri.set('lang', 'bg');

  return `${KARTI.Еконт.adres}?${parametri.toString()}`;
}

// --- Четенето ------------------------------------------------------------------

type Obekt = Record<string, unknown>;

function obekt(stoynost: unknown): Obekt | null {
  return typeof stoynost === 'object' && stoynost !== null && !Array.isArray(stoynost)
    ? (stoynost as Obekt)
    : null;
}

function tekst(stoynost: unknown): string {
  return typeof stoynost === 'string' ? stoynost.trim() : '';
}

/** Съобщението може да дойде и като JSON низ; нечетимото е „нищо“, не изключение. */
function danni(surovi: unknown): Obekt | null {
  if (typeof surovi === 'string') {
    try {
      return obekt(JSON.parse(surovi));
    } catch {
      return null;
    }
  }

  return obekt(surovi);
}

function vreme(ot: string, doKoga: string): string | null {
  return ot !== '' && doKoga !== '' ? `${ot}–${doKoga}` : null;
}

/**
 * Изборът от картата на Спиди или `null`. `event.origin` е
 * `https://services.speedy.bg`; полетата са `id`, `name`, `type` (`OFFICE`,
 * `APT`), `pickUpAllowed`, `address` и четирите за работното време.
 */
export function procheniSpidi(surovi: unknown): ProchetenOfis | null {
  const d = danni(surovi);

  if (d === null) {
    return null;
  }

  const adres = obekt(d.address);
  const id = typeof d.id === 'number' || typeof d.id === 'string' ? String(d.id).trim() : '';
  const ime = tekst(d.name);

  if (id === '' || ime === '' || adres === null) {
    return null;
  }

  const vid = tekst(d.type).toUpperCase();
  const delnik = vreme(tekst(d.workingTimeFrom), tekst(d.workingTimeTo));
  const sabota = vreme(tekst(d.workingTimeHalfFrom), tekst(d.workingTimeHalfTo));

  return {
    carrier: SPIDI,
    code: id,
    name: ime,
    isAutomat: vid === 'APT',
    city: tekst(adres.siteName),
    address: tekst(adres.localAddressString),
    rabotnoVreme: delnik === null
      ? null
      : sabota === null || sabota === delnik
        ? delnik
        : `Делнични ${delnik} · събота ${sabota}`,
    vBalgariya: adres.countryId === 100,
    priemaPratki: (vid === 'OFFICE' || vid === 'APT') && d.pickUpAllowed !== false,
  };
}

/**
 * Изборът от картата на Еконт или `null`. `event.origin` е
 * `https://officelocator.econt.com`; данните са в `office`. Адресът е
 * `fullAddress` без интервалите и без града отпред.
 */
export function procheniEkont(surovi: unknown): ProchetenOfis | null {
  const ofis = obekt(danni(surovi)?.office);

  if (ofis === null) {
    return null;
  }

  const adres = obekt(ofis.address);
  const grad = obekt(adres?.city);
  const darzhava = obekt(grad?.country);
  const kod = tekst(ofis.code);
  const ime = tekst(ofis.name);

  if (kod === '' || ime === '') {
    return null;
  }

  const imeNaGrada = tekst(grad?.name);
  let palen = tekst(adres?.fullAddress);

  // Само цялата дума на града: „София, …“ или „София ул. …“, не „Софийска 5“.
  if (imeNaGrada !== '' && palen.startsWith(imeNaGrada) && /^[\s,]/.test(palen.slice(imeNaGrada.length))) {
    palen = palen.slice(imeNaGrada.length).replace(/^[\s,]+/, '');
  }

  const vid = tekst(ofis.type);

  return {
    carrier: EKONT,
    code: kod,
    name: ime,
    isAutomat: vid === 'ekontomat',
    city: imeNaGrada,
    address: palen,
    rabotnoVreme: null,
    vBalgariya: tekst(darzhava?.code2).toUpperCase() === 'BG',
    priemaPratki: vid === 'office' || vid === 'ekontomat',
  };
}

/** Четенето за куриера, чиято карта е отворена. */
export function procheni(kurier: Kurier, surovi: unknown): ProchetenOfis | null {
  return kurier === SPIDI ? procheniSpidi(surovi) : procheniEkont(surovi);
}

/**
 * Защо изборът не върви, или `null`. Картите не са ограничени до България и
 * клиентът може сам да смени „Офиси“ с „Автомати“ във филтъра на Спиди —
 * затова и сървърът пак го проверява, но клиентът научава веднага.
 */
export function prichinaZaOtkaz(ofis: ProchetenOfis, kodNaMetoda: string): string | null {
  if (!ofis.vBalgariya) {
    return 'Доставяме само в България.';
  }

  // Сървърът отказва непълен офис (`checkout.office_invalid`); клиентът го научава веднага.
  if (ofis.city === '' || ofis.address === '') {
    return 'Картата не даде адреса на обекта. Избери го още веднъж или от списъка.';
  }

  if (!ofis.priemaPratki) {
    return 'Този обект не приема онлайн поръчки. Избери офис или автомат.';
  }

  if (kodNaMetoda === 'office' && ofis.isAutomat) {
    return 'Избра автомат, а доставката е до офис. Избери офис или смени начина на доставка.';
  }

  if (kodNaMetoda === 'locker' && !ofis.isAutomat) {
    return 'Избра офис, а доставката е до автомат. Избери автомат или смени начина на доставка.';
  }

  return null;
}

/**
 * Приема ли се съобщението: САМО от адреса на отворения куриер И от неговата
 * рамка. Чуждо `postMessage` от конзолата или от друга рамка не избира офис.
 */
export function otOtvorenataKarta(
  sabitie: { origin: string; source: unknown },
  kurier: Kurier,
  ramka: unknown,
): boolean {
  return ramka !== null && ramka !== undefined && sabitie.origin === KARTI[kurier].proizhod && sabitie.source === ramka;
}

/** Какво показва рамката: анимацията, картата или „Картата не отговаря“. */
export type SastoyanieNaKartata = 'zarezhda' | 'gotova' | 'ne-otgovarya';

/**
 * Състоянието на рамката. `load` идва и когато куриерът е недостъпен —
 * браузърът зарежда в рамката своята страница за грешка, а в чужда рамка не се
 * надниква. Затова картата е готова само ако и отделната проверка на адреса ѝ
 * (`dostapna`) е минала; мрежова грешка там е „Картата не отговаря“ веднага,
 * без да се чакат десетте секунди.
 *
 * @param dostapna `null` — проверката още чака.
 */
export function sastoyanieNaKartata({
  zaredena,
  dostapna,
  minaloVreme,
  bavna,
}: {
  zaredena: boolean;
  dostapna: boolean | null;
  minaloVreme: boolean;
  bavna: boolean;
}): SastoyanieNaKartata {
  if (dostapna === false) {
    return 'ne-otgovarya';
  }

  if (zaredena && dostapna === true && minaloVreme) {
    return 'gotova';
  }

  return bavna ? 'ne-otgovarya' : 'zarezhda';
}

/** Стойностите за поръчката — без белезите за проверката. */
export function zaPorachkata(ofis: ProchetenOfis): KartovOfis {
  return {
    carrier: ofis.carrier,
    code: ofis.code,
    name: ofis.name,
    isAutomat: ofis.isAutomat,
    city: ofis.city,
    address: ofis.address,
    rabotnoVreme: ofis.rabotnoVreme,
  };
}
