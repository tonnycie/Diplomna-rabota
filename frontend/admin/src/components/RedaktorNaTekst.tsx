import { useId, useRef, useState } from 'react';

/**
 * Разрешените етикети — същият бял списък като `HtmlSanitizer` на сървъра.
 * Повтарят се тук нарочно и това трябва да се каже: сървърът е властта, а
 * списъкът тук служи на две неща — какво пише в подсказката и какво показва
 * прегледът. Разминаване значи преглед, който обещава форматиране, а записът
 * го маха.
 */
const RAZRESHENI = new Set([
  'P',
  'BR',
  'STRONG',
  'EM',
  'UL',
  'OL',
  'LI',
  'A',
  'H3',
  'H4',
]);

/** Единственият разрешен атрибут, и само на връзка. */
const RAZRESHEN_ATRIBUT = 'href';

const BEZOPASNI_SHEMI = ['http:', 'https:', 'mailto:'];

function bezopasenAdres(stoynost: string): boolean {
  // Проверява се ДЕКОДИРАНИЯТ адрес без бели знаци: „java\nscript:“ и
  // „jav&#97;script:“ са един и същ опит, написан два начина.
  let adres = stoynost;

  try {
    adres = decodeURIComponent(stoynost);
  } catch {
    // Повреден процентен код: тогава се гледа както е дошъл.
  }

  const izchisten = adres.replace(/[\s\u0000-\u001F]/g, '').toLowerCase();

  if (izchisten.startsWith('/') || izchisten.startsWith('#')) {
    return true;
  }

  return BEZOPASNI_SHEMI.some((shema) => izchisten.startsWith(shema));
}

/**
 * Изчистен HTML за ПРЕГЛЕДА.
 *
 * Прегледът рисува онова, което редакторът е написал, тоест текст, който не е
 * минал през сървъра. Без това изчистване `<script>` в полето би се изпълнил
 * в самия панел — на страница, която държи достъп до целия каталог. Записът
 * пак минава през санитизатора на сървъра; тази функция не го замества, а
 * пази екрана, докато се пише.
 */
export function izchistiHtmlZaPregled(surov: string): string {
  const dokument = new DOMParser().parseFromString(`<div>${surov}</div>`, 'text/html');
  const koren = dokument.body.firstElementChild;

  if (!koren) {
    return '';
  }

  function obhodi(vazel: Element) {
    // Назад: махането на дете мести следващите, а при обхождане напред
    // пропуснатият елемент е точно онзи, който трябва да падне.
    for (let nomer = vazel.children.length - 1; nomer >= 0; nomer--) {
      const dete = vazel.children[nomer];

      if (!dete) {
        continue;
      }

      obhodi(dete);

      if (!RAZRESHENI.has(dete.tagName)) {
        // Съдържанието на непознат етикет остава — <div>текст</div> дава
        // „текст“. Изключение са онези, при които съдържанието само е
        // опасно: скриптът и стилът падат целите.
        if (dete.tagName === 'SCRIPT' || dete.tagName === 'STYLE') {
          dete.remove();
        } else {
          dete.replaceWith(...Array.from(dete.childNodes));
        }

        continue;
      }

      for (const atribut of Array.from(dete.attributes)) {
        const ime = atribut.name.toLowerCase();

        if (dete.tagName === 'A' && ime === RAZRESHEN_ATRIBUT && bezopasenAdres(atribut.value)) {
          continue;
        }

        dete.removeAttribute(atribut.name);
      }

      if (dete.tagName === 'A') {
        dete.setAttribute('rel', 'nofollow noopener');
        dete.setAttribute('target', '_blank');
      }
    }
  }

  obhodi(koren);

  return koren.innerHTML;
}

interface Instrument {
  etiket: string;
  podskazka: string;
  predi: string;
  sled: string;
}

/**
 * Лентата с бутони. Всеки слага етикет около избраното — не „стил“, а точно
 * онзи етикет, който сървърът пази.
 *
 * Нарочно НЕ е contentEditable с execCommand: той произвежда `<div>` и
 * `<span style>`, които белият списък после маха, тоест редакторът вижда
 * форматиране на екрана, натиска запис и половината изчезва. Поле с етикети и
 * преглед не обещава нищо, което записът да отмени.
 */
const INSTRUMENTI: Instrument[] = [
  { etiket: 'Абзац', podskazka: 'Нов абзац', predi: '<p>', sled: '</p>' },
  { etiket: 'Силно', podskazka: 'Силно изпъкване', predi: '<strong>', sled: '</strong>' },
  { etiket: 'Наклонено', podskazka: 'Наклонен текст', predi: '<em>', sled: '</em>' },
  { etiket: 'Подзаглавие', podskazka: 'Подзаглавие в описанието', predi: '<h3>', sled: '</h3>' },
  { etiket: 'Списък', podskazka: 'Списък с точки', predi: '<ul>\n  <li>', sled: '</li>\n</ul>' },
  { etiket: 'Номериран', podskazka: 'Номериран списък', predi: '<ol>\n  <li>', sled: '</li>\n</ol>' },
  { etiket: 'Връзка', podskazka: 'Връзка към страница', predi: '<a href="https://">', sled: '</a>' },
];

interface RedaktorProps {
  id: string;
  value: string;
  onChange: (stoynost: string) => void;
  rows?: number;
  'aria-invalid'?: true | undefined;
  'aria-describedby'?: string | undefined;
}

export function RedaktorNaTekst({
  id,
  value,
  onChange,
  rows = 14,
  'aria-invalid': nevalidno,
  'aria-describedby': opisanOt,
}: RedaktorProps) {
  const poleRef = useRef<HTMLTextAreaElement>(null);
  const [pregled, setPregled] = useState(false);
  const pregledId = useId();

  function obvii(instrument: Instrument) {
    const pole = poleRef.current;

    if (!pole) {
      return;
    }

    const nachalo = pole.selectionStart;
    const kray = pole.selectionEnd;
    const izbrano = value.slice(nachalo, kray);

    const novo =
      value.slice(0, nachalo) +
      instrument.predi +
      izbrano +
      instrument.sled +
      value.slice(kray);

    onChange(novo);

    // Фокусът се връща в полето с курсор след вмъкнатото: иначе следващият
    // натиснат бутон слага етикет в началото на текста.
    requestAnimationFrame(() => {
      pole.focus();

      const sled = nachalo + instrument.predi.length + izbrano.length;

      pole.setSelectionRange(sled, sled);
    });
  }

  return (
    <div className="red-tekst">
      <div className="red-tekst__lenta">
        {INSTRUMENTI.map((instrument) => (
          <button
            key={instrument.etiket}
            type="button"
            className="red-tekst__but"
            title={instrument.podskazka}
            onClick={() => obvii(instrument)}
          >
            {instrument.etiket}
          </button>
        ))}

        <button
          type="button"
          className={pregled ? 'red-tekst__but red-tekst__but--akt' : 'red-tekst__but'}
          aria-expanded={pregled}
          aria-controls={pregledId}
          onClick={() => setPregled((predishno) => !predishno)}
        >
          Преглед
        </button>
      </div>

      <textarea
        ref={poleRef}
        id={id}
        className="forma__vhod red-tekst__pole"
        rows={rows}
        value={value}
        spellCheck
        aria-invalid={nevalidno}
        aria-describedby={opisanOt}
        onChange={(event) => onChange(event.target.value)}
      />

      {pregled && (
        <div className="red-tekst__pregled" id={pregledId}>
          <p className="red-tekst__nadpis">Така ще изглежда на страницата:</p>

          {/* Изчистено преди рисуване: текстът е написан тук и не е минал
              през сървъра. */}
          <div
            className="red-tekst__sadarzhanie"
            dangerouslySetInnerHTML={{ __html: izchistiHtmlZaPregled(value) }}
          />
        </div>
      )}
    </div>
  );
}

/** Подсказката под полето. Изнесена, за да е един и същ текст навсякъде. */
export const PODSKAZKA_ZA_HTML =
  'Разрешени етикети: абзац, силно, наклонено, подзаглавие, списък и връзка.'
  + ' Всичко останало сървърът маха при записа — включително скриптове и'
  + ' вмъкнати рамки.';
