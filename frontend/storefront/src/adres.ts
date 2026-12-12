import { useCallback, useEffect, useState } from 'react';

/**
 * Адресът на страницата, без библиотека за маршрути (решение Р73).
 *
 * Витрината НЕ ползва react-router, макар панелът да го ползва. Причината е
 * в Р1: всеки адрес на витрината се рендира от сървъра — ASP.NET връща
 * готовия HTML, React го поема. Тоест работата на маршрутизатора — да реши
 * кой изглед отговаря на кой адрес — вече е свършена от сървъра, и то
 * двойно: същият адрес трябва да дава същата страница и без JavaScript.
 *
 * Остава само вътрешното състояние: филтри, подредба, страница. То е един
 * адрес и един `pushState`, значи е този файл. Маршрутизатор тук би добавил
 * зависимост и ВТОРИ източник на истината за адреса — а когато два източника
 * се разминат, посетителят вижда списък, който не отговаря на лентата си с
 * филтри.
 */
export interface Adres {
  path: string;
  search: string;

  /** Сменя адреса без презареждане и прерисува страницата. */
  idi: (nakade: string, zameni?: boolean) => void;
}

export function useAdres(): Adres {
  const [mesto, setMesto] = useState(() => ({
    path: window.location.pathname,
    search: window.location.search,
  }));

  // Бутонът „Назад“ трябва да връща предишните филтри. Без това
  // състоянието и адресът се разминават при първото натискане.
  useEffect(() => {
    function sinhronizirai() {
      setMesto({ path: window.location.pathname, search: window.location.search });
    }

    window.addEventListener('popstate', sinhronizirai);
    return () => window.removeEventListener('popstate', sinhronizirai);
  }, []);

  const idi = useCallback((nakade: string, zameni = false) => {
    const [path, search = ''] = nakade.split('?');

    if (zameni) {
      window.history.replaceState(null, '', nakade);
    } else {
      window.history.pushState(null, '', nakade);
    }

    setMesto({ path: path ?? '/', search: search === '' ? '' : `?${search}` });
  }, []);

  return { ...mesto, idi };
}
