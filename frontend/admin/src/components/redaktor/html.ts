import { patVMagazina } from '../../vitrina';

/*
 * HTML-ът на влизане в редактора и на излизане от него. Чисти функции, без TipTap.
 *
 * Списъкът с позволеното е на сървъра (`HtmlSanitizer`, Р196). Тук се пази само
 * едно: излезлото от редактора да мине през него непроменено.
 */

/** Адресите, които пуска `HtmlSanitizer.BezopasenAdres`. TipTap сам пуска и `tel:`, и `ftp:`. */
export function dobarAdres(adres: string | undefined): boolean {
  return /^(https?:\/\/|mailto:|\/|#)/i.test((adres ?? '').replace(/[\s\u0000-\u001f]/g, ''));
}

/** Схема като „tel:“. „pero.bg:8080“ и „localhost:5173“ са адрес с порт. */
const SHEMA = /^(?![^/:]*\.[^/:]*:\d)(?!localhost:\d)[a-z][a-z0-9+.-]*:/i;

/** Какво пише, когато `opraviAdres` не познае адреса. */
export const LOSH_ADRES =
  'Адресът започва с https://, с mailto: или с „/“ за страница от магазина.';

/**
 * Написаното в полето „Адрес“ като адрес за връзка, или null, когато не е такъв.
 * Човекът пише „pero.bg/x“ и имейл, а не пълния им вид.
 */
export function opraviAdres(napisano: string): string | null {
  const adres = napisano.trim();

  if (/^[^\s@/:]+@[^\s@/:]+\.[^\s@/:]+$/.test(adres)) {
    return `mailto:${adres}`;
  }

  if (/^(\/|#|mailto:.)/i.test(adres)) {
    return adres;
  }

  if (/^https?:\/\//i.test(adres)) {
    return URL.canParse(adres) ? patVMagazina(adres) : null;
  }

  // Без схема е сайт само ако прилича на такъв: „pero“ и „виж тук“ не са.
  const sait = `https://${adres}`;

  return !SHEMA.test(adres) && /^(localhost|[^\s/]+\.[^\s/]+)/i.test(adres)
    && !/\s/.test(adres) && URL.canParse(sait)
    ? patVMagazina(sait)
    : null;
}

const platno = document.createElement('canvas').getContext('2d');

/** Всеки цвят, който браузърът разбира, като `#rrggbb`. Непознатият и прозрачният дават null. */
export function kamHex(cvyat: string): string | null {
  if (!platno || cvyat === '' || !CSS.supports('color', cvyat)) {
    return null;
  }

  platno.fillStyle = cvyat;

  return /^#[0-9a-f]{6}$/.test(platno.fillStyle) ? platno.fillStyle : null;
}

const MARKER = '<div data-poveche=""></div>';

/**
 * ProseMirror не вижда коментари, затова маркерът влиза в редактора като елемент.
 * В статията заглавие 1 е самото заглавие на статията: `h1` от „Код“ се чете като `h2`.
 */
export function vRedaktora(html: string, statiya = false): string {
  const sMarker = html.replace(/<!--\s*more\s*-->/g, MARKER);

  return statiya ? sMarker.replace(/<(\/?)h1(?=[\s>/])/gi, '<$1h2') : sMarker;
}

/**
 * Онова, което отива на сървъра: маркерът е коментар, цветът е `#rrggbb` (Chrome го дава като
 * `rgb(…)`), а празният абзац накрая, който добавя TipTap, го няма.
 */
export function otRedaktora(html: string): string {
  const dvoyka = (chislo: string) => Number(chislo).toString(16).padStart(2, '0');

  return html
    .replaceAll(MARKER, '<!--more-->')
    .replace(
      /(<span style="color: )rgb\((\d+), (\d+), (\d+)\)/g,
      (_, predi: string, r: string, g: string, b: string) =>
        `${predi}#${dvoyka(r)}${dvoyka(g)}${dvoyka(b)}`,
    )
    .replace(/(<p[^>]*><\/p>)+$/, '');
}

/** Кое се чете и под какво име го търси TipTap. */
const OSTAVAT = [
  ['font-weight', 'font-weight'],
  ['font-style', 'font-style'],
  ['text-decoration-line', 'text-decoration'],
] as const;

/**
 * Поставеното отвън пази удебеляване, наклон и зачертаване, но не и чуждите цветове и
 * подравняване. Копираното от наш редактор остава цяло.
 */
export function chistoPostavyane(html: string): string {
  if (html.includes('data-pm-slice')) {
    return html;
  }

  const { body } = new DOMParser().parseFromString(html, 'text/html');

  chistiStilovete(body);

  return body.innerHTML;
}

/**
 * Поставянето в статията: като в описанието, а отгоре — без чужди `class` и
 * `data-*`, от които редакторът би познал блок (колони, видео, продукт), и с
 * `h1` като `h2`. Копираното от наш редактор си пази блоковете.
 */
export function chistoPostavyaneZaStatiya(html: string): string {
  const { body } = new DOMParser().parseFromString(html, 'text/html');

  // Таблицата се пази (5.2), но без сливане на клетки: клетка с `colspan` става
  // толкова клетки, текстът е в първата. Иначе проверката на таблицата слага
  // липсващата клетка отпред и текстът се мести (капан 6).
  for (const kletka of body.querySelectorAll('td[colspan], th[colspan]')) {
    const broy = Math.min(Math.max(parseInt(kletka.getAttribute('colspan') ?? '1', 10) || 1, 1), 50);

    kletka.removeAttribute('colspan');

    for (let i = 1; i < broy; i++) {
      kletka.after(body.ownerDocument.createElement(kletka.tagName.toLowerCase()));
    }
  }

  // Слятата по вертикала клетка (`rowspan`) — по същия начин: празна клетка на
  // същото място в следващите редове. Иначе те са с клетка по-малко, проверката
  // я слага накрая и текстът се мести наляво (прегледът). Редовете се минават
  // отгоре надолу: вмъкнатото по-горе вече е на мястото си.
  for (const tablitsa of body.querySelectorAll('table')) {
    const redove = [...tablitsa.rows];

    redove.forEach((red, nomer) => {
      for (const kletka of [...red.cells]) {
        const broy = Math.min(Math.max(parseInt(kletka.getAttribute('rowspan') ?? '1', 10) || 1, 1), 50);
        const myasto = [...red.cells].indexOf(kletka);

        kletka.removeAttribute('rowspan');

        for (let i = 1; i < broy && nomer + i < redove.length; i++) {
          const sledvasht = redove[nomer + i]!;
          const prazna = body.ownerDocument.createElement(kletka.tagName.toLowerCase());

          sledvasht.insertBefore(prazna, sledvasht.cells[myasto] ?? null);
        }
      }
    });
  }

  for (const zaglavie of body.querySelectorAll('h1')) {
    const h2 = body.ownerDocument.createElement('h2');

    h2.append(...zaglavie.childNodes);

    for (const { name, value } of zaglavie.attributes) {
      h2.setAttribute(name, value);
    }

    zaglavie.replaceWith(h2);
  }

  if (!html.includes('data-pm-slice')) {
    chistiStilovete(body, true);

    for (const element of body.querySelectorAll('*')) {
      for (const { name } of [...element.attributes]) {
        if (name === 'class' || name.startsWith('data-')) {
          element.removeAttribute(name);
        }
      }
    }
  }

  return body.innerHTML;
}

function chistiStilovete(body: HTMLElement, statiya = false) {
  // В описанието таблицата не се пази: без интервала „Тегло“ и „20 г“ от съседни
  // клетки се слепват. В статията клетките остават клетки (5.2).
  if (!statiya) {
    for (const kletka of body.querySelectorAll('td, th')) {
      kletka.append(' ');
    }
  }

  for (const element of body.querySelectorAll<HTMLElement>('[style]')) {
    // Заглавието е дебело само по себе си: сайтовете го казват и в `style`.
    const pazi = /^H[1-6]$/.test(element.tagName) ? [] : OSTAVAT;
    const stil = pazi.map(([ot, kato]) => [kato, element.style.getPropertyValue(ot)] as const);

    // Google Docs огражда всичко в `<b style="font-weight:normal">`.
    if (element.matches('b, strong') && /^(normal|[1-4]00)$/.test(element.style.fontWeight)) {
      element.replaceWith(...element.childNodes);
      continue;
    }

    element.removeAttribute('style');

    for (const [ime, stoynost] of stil) {
      element.style.setProperty(ime, stoynost);
    }
  }
}

/**
 * Само за таба „Код“: всеки блок е на свой ред. Точката губи своя `<p>`, но само
 * когато в нея няма друго: точка с вложен списък остава цяла. Блоковете на
 * статията (`div`, `figure`) също са на свой ред; в описанията на продукта ги няма.
 */
export function naRedove(html: string): string {
  return html
    .replace(/<li><p>((?:(?!<\/?p[ >]).)*)<\/p><\/li>/g, '<li>$1</li>')
    .replace(
      /(<\/(?:p|h[1-6]|ul|ol|li|blockquote|summary|details)>|<hr ?\/?>|<img[^>]*>|<!--more-->|<(?:ul|ol|blockquote)>)(?!\n|<\/li>)/g,
      '$1\n',
    )
    .replace(/(<div[^>]*>(?!<\/div>)|<\/div>|<\/figure>)(?!\n)/g, '$1\n')
    // Всеки ред на таблицата е на един ред (5.2, капан 8): без новите редове след
    // `</p>` в клетките.
    .replace(/<table[^>]*>[\s\S]*?<\/table>\n?/g, (tablitsa) =>
      `${tablitsa.replace(/\n/g, '').replace(/(<tbody>|<\/tr>)/g, '$1\n')}\n`)
    .trim();
}
