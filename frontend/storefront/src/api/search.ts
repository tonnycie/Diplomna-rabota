import { useQuery } from '@tanstack/react-query';
import { apiGet } from './client';

/** Прагът е и в сървъра (`CatalogLimits.MinimumZnaciZaTarsene`): две букви съвпадат с половин каталог. */
export const SEARCH_MIN_LENGTH = 3;

/** Една подсказка, както я връща `/api/catalog/suggest`. */
export interface SuggestEntry {
  kind: 'product' | 'category' | 'brand';
  label: string;
  name: string;
  url: string;
  imageMediaAssetId: string | null;
  price: number | null;
  priceBgn: number | null;
}

export interface SuggestGroups {
  products: SuggestEntry[];
  categories: SuggestEntry[];
  brands: SuggestEntry[];
}

/**
 * Трите групи, слепени в един списък — продуктите първи. Макетът рисува един
 * списък с етикет под името, значи сглобяването е работа на витрината, а
 * сървърът връща групите, за да не се налага да се гадае кое е продукт.
 */
export function flatten(groups: SuggestGroups | undefined): SuggestEntry[] {
  if (!groups) {
    return [];
  }

  return [...groups.products, ...groups.categories, ...groups.brands];
}

export function useSuggest(query: string) {
  const trimmed = query.trim();

  return useQuery({
    queryKey: ['catalog', 'suggest', trimmed],
    queryFn: () => apiGet<SuggestGroups>(`/api/catalog/suggest?q=${encodeURIComponent(trimmed)}`),
    enabled: trimmed.length >= SEARCH_MIN_LENGTH,
    staleTime: 60_000,
    // Докато идва новият отговор, панелът показва стария вместо да мигне
    // празен. Същото прави и макетът: спинър върху видими резултати.
    placeholderData: (previous) => previous,
  });
}
