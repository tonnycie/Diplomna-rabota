import { useEffect, useState } from 'react';

/**
 * Изчаква, докато писането спре. Без това всяка буква в търсачката е заявка
 * към сървъра: „Иванов“ значи шест заявки, от които пет са за изхвърляне, а
 * последната може да се върне първа и да покаже резултати за „Иван“.
 */
export function useOtlozheno<T>(stoynost: T, zabavyane = 300): T {
  const [otlozhena, setOtlozhena] = useState(stoynost);

  useEffect(() => {
    const chasovnik = setTimeout(() => setOtlozhena(stoynost), zabavyane);

    return () => clearTimeout(chasovnik);
  }, [stoynost, zabavyane]);

  return otlozhena;
}
