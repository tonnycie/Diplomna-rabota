import { useQuery } from '@tanstack/react-query';

import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, tarsiMarki } from '../api/marki';
import { SASTOYANIYA_PRODUKTI } from '../api/produkti';

/** Филтрите, които стигат до сървъра. Състоянието не е тук: то е в адреса. */
export interface ProductFilterValues {
  categoryId: string;
  includeSubcategories: boolean;
  brandId: string;
  lowStock: boolean;
}

export const PRAZNI_FILTRI: ProductFilterValues = {
  categoryId: '',
  includeSubcategories: true,
  brandId: '',
  lowStock: false,
};

/**
 * Менютата, които още не са свързани (Р174). Изборът в тях се вижда и остава,
 * но не влиза в заявката, а екранът казва кои са: филтър, който мълчаливо не
 * прави нищо, изглежда като дефект.
 *
 * Кодове за сървъра няма НАРОЧНО: договорът още не е решен и измислен код би
 * изглеждал като решение. Стойността е самият надпис.
 */
const VID = { ime: 'Видове продукти', opcii: ['Обикновен', 'Продукт с вариации'] };

const SLED_SASTOYANIETO = [
  {
    ime: 'Видимост',
    opcii: ['В магазина и търсачката', 'В магазина', 'Само резултати от търсенето', 'Скрит'],
  },
  { ime: 'SEO', opcii: ['Good', 'Ok', 'Bad', 'Keyword not set'] },
  { ime: 'AI SEO', opcii: ['Good', 'Ok', 'Bad'] },
];

/** Избраното в тях: надписът на менюто → надписът на опцията. */
export type PendingFilterValues = Record<string, string>;

/** В кои от тях е избрано нещо, в реда на лентата. */
export function izbraniBezDeystvie(izbrano: PendingFilterValues): string[] {
  return [VID, ...SLED_SASTOYANIETO].map(({ ime }) => ime).filter((ime) => izbrano[ime]);
}

interface MenyuProps {
  /** Надписът е и името за екранния четец, и опцията „без филтър“. */
  ime: string;
  /** Друг текст на първата опция, когато списъкът го няма. */
  prazno?: string;
  value: string;
  onChange: (value: string) => void;
  opcii: { value: string; etiket: string }[];
}

function Menyu({ ime, prazno = ime, value, onChange, opcii }: MenyuProps) {
  return (
    <select
      className="tabl__tarsene prod-menyu"
      aria-label={ime}
      value={value}
      onChange={(event) => onChange(event.target.value)}
    >
      <option value="">{prazno}</option>
      {opcii.map((opciya) => (
        <option key={opciya.value} value={opciya.value}>
          {opciya.etiket}
        </option>
      ))}
    </select>
  );
}

interface ProduktiFiltriProps {
  filters: ProductFilterValues;
  onFiltersChange: (filters: ProductFilterValues) => void;
  /** Един от кодовете в менюто или празно. */
  status: string;
  onStatusChange: (status: string) => void;
  pending: PendingFilterValues;
  onPendingChange: (pending: PendingFilterValues) => void;
}

/** Менютата и отметките над таблицата с продукти. */
export function ProduktiFiltri({
  filters,
  onFiltersChange,
  status,
  onStatusChange,
  pending,
  onPendingChange,
}: ProduktiFiltriProps) {
  // Дървото и марките се четат веднъж и стоят: двата падащи списъка се
  // отварят при всяко филтриране, а дървото е десетки възела.
  const { data: darvo } = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    staleTime: 5 * 60 * 1000,
  });

  const { data: marki, isLoadingError: markiteGiNyama } = useQuery({
    queryKey: ['marki', 'spisak-za-filtar'],
    queryFn: () =>
      tarsiMarki({
        search: '',
        isActive: '',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: 200,
      }),
    staleTime: 5 * 60 * 1000,
  });

  function menyuBezDeystvie({ ime, opcii }: typeof VID) {
    return (
      <Menyu
        key={ime}
        ime={ime}
        value={pending[ime] ?? ''}
        onChange={(value) => onPendingChange({ ...pending, [ime]: value })}
        opcii={opcii.map((opciya) => ({ value: opciya, etiket: opciya }))}
      />
    );
  }

  return (
    <>
      <Menyu
        ime="Категории"
        value={filters.categoryId}
        onChange={(categoryId) => onFiltersChange({ ...filters, categoryId })}
        opcii={(darvo ? splesni(darvo) : []).map((red) => ({
          value: red.vazel.id,

          // Тирето показва нивото: „Lamy“ под „Писалки с перо“ е различно от
          // „Lamy“ като корен, а отстъп с интервали в падащ списък не личи.
          etiket: `${'— '.repeat(red.roditeli.length)}${red.vazel.name}`,
        }))}
      />

      <Menyu
        ime="Марки"
        prazno={markiteGiNyama ? MARKITE_NE_SE_ZAREDIHA : undefined}
        value={filters.brandId}
        onChange={(brandId) => onFiltersChange({ ...filters, brandId })}
        opcii={(marki?.items ?? []).map((marka) => ({ value: marka.id, etiket: marka.name }))}
      />

      {menyuBezDeystvie(VID)}

      <Menyu
        ime="Състояние"
        value={status}
        onChange={onStatusChange}
        opcii={SASTOYANIYA_PRODUKTI.map((edno) => ({ value: edno.kod, etiket: edno.etiket }))}
      />

      {SLED_SASTOYANIETO.map(menyuBezDeystvie)}

      <label className="prod-otmetka">
        <input
          type="checkbox"
          checked={filters.includeSubcategories}
          disabled={filters.categoryId === ''}
          onChange={(event) =>
            onFiltersChange({ ...filters, includeSubcategories: event.target.checked })
          }
        />
        {/* Включено по подразбиране: филтър по „Писалки“, който не показва
            онова в „Писалки / Lamy“, лъже всеки път, когато дървото има
            повече от едно ниво. */}
        с подкатегориите
      </label>

      <label className="prod-otmetka">
        <input
          type="checkbox"
          checked={filters.lowStock}
          onChange={(event) => onFiltersChange({ ...filters, lowStock: event.target.checked })}
        />
        под прага
      </label>
    </>
  );
}
