import { useQuery } from '@tanstack/react-query';
import { apiGet } from './client';

export const SEARCH_MIN_LENGTH = 3;

export interface SuggestItem {
  name: string;
  kind: string;
  price: string;
  icon: string;
  url: string;
}

export interface SuggestResponse {
  items: SuggestItem[];
  total: number;
}

export function useSuggest(query: string) {
  const trimmed = query.trim();

  return useQuery({
    queryKey: ['search', 'suggest', trimmed],
    queryFn: () => apiGet<SuggestResponse>(`/api/search/suggest?q=${encodeURIComponent(trimmed)}`),
    enabled: trimmed.length >= SEARCH_MIN_LENGTH,
    staleTime: 60_000,
    // Докато идва новият отговор, панелът показва стария вместо да мигне
    // празен. Същото прави и макетът: спинър върху видими резултати.
    placeholderData: (previous) => previous,
  });
}