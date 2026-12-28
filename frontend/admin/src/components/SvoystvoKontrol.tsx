import { useQuery } from '@tanstack/react-query';

import { vzemiStoynostite } from '../api/atributi';
import type { AttributeValueItem } from '../api/atributi';
import type { ProductSpecItem, ProductSpecInput } from '../api/produkt-sadarzhanie';

/**
 * Контролите по вид на свойство, общи за стария таб „Спецификации“
 * (`ProduktSpecifikacii`) и за новия „Атрибути“ (`ProduktAtributi`, Р216).
 * Изнесени оттам без ред поведение: двата таба пишат в едно и също API и
 * разминаване между контролите им значи стойност, която се записва от единия
 * екран и не се чете от другия.
 *
 * Стиловете са в `pages/Produkti.css` (и `atr-mostra` в `pages/Atributi.css`);
 * тук нарочно няма импорт на CSS, за да не променя кой стил кога се зарежда.
 */

/** Стойностите на един атрибут, както ги държи екранът. */
export interface Izbor {
  valueIds: string[];
  rawValue: string;
  akcent: boolean;
}

export const RECHNIKOVI = new Set(['Select', 'MultiSelect', 'Swatch']);

/**
 * Колко акцента препоръчва проучването. Над шест списъкът спира да се
 * сканира — а блокът „Накратко“ съществува именно защото се сканира.
 */
export const MNOGO_AKCENTI = 6;

export function otSarvara(specs: ProductSpecItem[]): Record<string, Izbor> {
  const izbori: Record<string, Izbor> = {};

  for (const svoystvo of specs) {
    izbori[svoystvo.attributeId] = {
      valueIds: svoystvo.values
        .map((stoynost) => stoynost.attributeValueId)
        .filter((id): id is string => id !== null),
      rawValue: svoystvo.values.find((stoynost) => stoynost.rawValue !== null)?.rawValue ?? '',
      akcent: svoystvo.isHighlight,
    };
  }

  return izbori;
}

export function kamZayavka(
  specs: ProductSpecItem[],
  izbori: Record<string, Izbor>,
): ProductSpecInput[] {
  const redove: ProductSpecInput[] = [];

  for (const svoystvo of specs) {
    const izbor = izbori[svoystvo.attributeId];

    if (!izbor) {
      continue;
    }

    // Отметката е на АТРИБУТА, а редовете са по стойност: „материал: месинг
    // и лак“ е едно свойство с две стойности и един акцент. Затова всеки ред
    // на атрибута носи една и съща стойност — половин атрибут отметнат е
    // невъзможно състояние.
    if (RECHNIKOVI.has(svoystvo.inputKind)) {
      for (const attributeValueId of izbor.valueIds) {
        redove.push({
          attributeId: svoystvo.attributeId,
          attributeValueId,
          rawValue: null,
          isHighlight: izbor.akcent,
        });
      }

      continue;
    }

    const tekst = izbor.rawValue.trim();

    if (tekst.length > 0) {
      redove.push({
        attributeId: svoystvo.attributeId,
        attributeValueId: null,
        rawValue: tekst,
        isHighlight: izbor.akcent,
      });
    }
  }

  return redove;
}

export interface EdnoSvoystvoProps {
  svoystvo: ProductSpecItem;
  izbor: Izbor;
  mozheDaPishe: boolean;
  onSmyana: (izbor: Izbor) => void;
  onTekst: (izbor: Izbor) => void;
  onNapuskane: () => void;
}

/**
 * Едно свойство: контролът му и отметката „Акцент“ под него.
 *
 * Отметката се вижда само когато свойството ИМА стойност: празно свойство не
 * може да е акцент, а отметка, която не прави нищо, е покана за недоумение.
 */
export function EdnoSvoystvo(props: EdnoSvoystvoProps) {
  const { izbor, mozheDaPishe, onSmyana } = props;

  const imaStoynost = izbor.valueIds.length > 0 || izbor.rawValue.trim().length > 0;

  return (
    <div className="prod-svoystvo">
      <Kontrol {...props} />

      {imaStoynost && (
        <label className="prod-akcent">
          <input
            type="checkbox"
            checked={izbor.akcent}
            disabled={!mozheDaPishe}
            onChange={(event) => onSmyana({ ...izbor, akcent: event.target.checked })}
          />
          Акцент
          <span className="prod-akcent__pomosht">
            Показва се в „Накратко“ над описанието.
          </span>
        </label>
      )}
    </div>
  );
}

export function Kontrol({
  svoystvo,
  izbor,
  mozheDaPishe,
  onSmyana,
  onTekst,
  onNapuskane,
}: EdnoSvoystvoProps) {
  const rechnikov = RECHNIKOVI.has(svoystvo.inputKind);

  // Речникът се чете по атрибут и се пази в кеша под същия ключ като в
  // матрицата на вариантите: един и същ списък, една заявка.
  const stoynosti = useQuery({
    queryKey: ['atribut-stoynosti', svoystvo.attributeId],
    queryFn: () => vzemiStoynostite(svoystvo.attributeId),
    enabled: rechnikov,
    staleTime: 5 * 60 * 1000,
  });

  const nalichni = (stoynosti.data ?? []).filter(
    (stoynost) => stoynost.isActive || izbor.valueIds.includes(stoynost.id),
  );

  const etiket = (
    <span className="forma__etiket">
      {svoystvo.name}
      {svoystvo.unit && <span className="prod-edinica"> ({svoystvo.unit})</span>}
    </span>
  );

  if (svoystvo.inputKind === 'MultiSelect') {
    return (
      <fieldset className="forma__pole prod-pole--shiroko">
        <legend className="forma__etiket">{svoystvo.name}</legend>

        {nalichni.length === 0 && <p className="prod-prazno">Няма стойности.</p>}

        <div className="prod-otmetki">
          {nalichni.map((stoynost) => (
            <label className="prod-otmetka" key={stoynost.id}>
              <input
                type="checkbox"
                checked={izbor.valueIds.includes(stoynost.id)}
                disabled={!mozheDaPishe}
                onChange={(event) =>
                  onSmyana({
                    ...izbor,
                    valueIds: event.target.checked
                      ? [...izbor.valueIds, stoynost.id]
                      : izbor.valueIds.filter((id) => id !== stoynost.id),
                  })
                }
              />
              {stoynost.name}
            </label>
          ))}
        </div>
      </fieldset>
    );
  }

  if (rechnikov) {
    return (
      <label className="forma__pole">
        {etiket}

        <select
          className="forma__vhod"
          value={izbor.valueIds[0] ?? ''}
          disabled={!mozheDaPishe}
          onChange={(event) =>
            onSmyana({
              ...izbor,
              valueIds: event.target.value === '' ? [] : [event.target.value],
            })
          }
        >
          <option value="">—</option>
          {nalichni.map((stoynost) => (
            <option key={stoynost.id} value={stoynost.id}>
              {stoynost.name}
            </option>
          ))}
        </select>

        {svoystvo.inputKind === 'Swatch' && <Mostra stoynosti={nalichni} izbor={izbor} />}
      </label>
    );
  }

  if (svoystvo.inputKind === 'Boolean') {
    return (
      <label className="forma__pole">
        {etiket}

        <select
          className="forma__vhod"
          value={izbor.rawValue}
          disabled={!mozheDaPishe}
          onChange={(event) => onSmyana({ ...izbor, rawValue: event.target.value })}
        >
          <option value="">—</option>
          <option value="true">да</option>
          <option value="false">не</option>
        </select>
      </label>
    );
  }

  return (
    <label className="forma__pole">
      {etiket}

      <input
        className="forma__vhod"
        type={svoystvo.inputKind === 'Number' ? 'number' : 'text'}
        step={svoystvo.inputKind === 'Number' ? 'any' : undefined}
        value={izbor.rawValue}
        maxLength={400}
        disabled={!mozheDaPishe}
        onChange={(event) => onTekst({ ...izbor, rawValue: event.target.value })}
        onBlur={onNapuskane}
      />

      {svoystvo.inputKind === 'Number' && (
        <span className="forma__podskazka">
          Само числото. Мерната единица е на атрибута — иначе сортирането и
          лентата „от–до“ във филтрите стават невъзможни.
        </span>
      )}
    </label>
  );
}

/** Квадратчето до избраната мостра: цветът се вижда, не само името му. */
export function Mostra({ stoynosti, izbor }: { stoynosti: AttributeValueItem[]; izbor: Izbor }) {
  const izbrana = stoynosti.find((stoynost) => stoynost.id === izbor.valueIds[0]);

  if (!izbrana?.swatchHex) {
    return null;
  }

  return (
    <span
      className="atr-mostra"
      style={{
        background: izbrana.swatchHex2
          ? `linear-gradient(135deg, ${izbrana.swatchHex} 50%, ${izbrana.swatchHex2} 50%)`
          : izbrana.swatchHex,
      }}
      aria-hidden="true"
    />
  );
}
