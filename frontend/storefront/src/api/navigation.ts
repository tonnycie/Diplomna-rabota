import { useQuery } from '@tanstack/react-query';
import { apiGet } from './client';

export interface MenuColumn {
  title: string;
  items: string[];
}

export interface MenuCard {
  name: string;
}

export interface MenuSpot {
  tag: string;
  badge: string | null;
  name: string;
  price: string;
  oldPrice: string | null;
  cta: string;
}

export interface MenuPromo {
  tag: string;
  cta: string;
}

export interface MenuEntry {
  id: string;
  label: string;
  isCurrent: boolean;
  isMarked: boolean;
  columns: MenuColumn[];
  quick: string[];
  cards: MenuCard[];
  spot: MenuSpot | null;
  promo: MenuPromo | null;
  allLabel: string | null;
  hasPanel: boolean;
}

export function useMenu() {
  return useQuery({
    queryKey: ['navigation', 'menu'],
    queryFn: () => apiGet<MenuEntry[]>('/api/navigation/menu'),
    staleTime: 10 * 60_000,
  });
}