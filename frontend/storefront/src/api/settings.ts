import { useQuery } from '@tanstack/react-query';
import { apiGet } from './client';

export interface SiteSettings {
  name: string;
  tagline: string;
  email: string;
  phone: string;
  address: string;
  workingHours: string;
}

export function useSiteSettings() {
  return useQuery({
    queryKey: ['settings', 'public'],
    queryFn: () => apiGet<SiteSettings>('/api/settings/public'),
    staleTime: 5 * 60_000,
  });
}