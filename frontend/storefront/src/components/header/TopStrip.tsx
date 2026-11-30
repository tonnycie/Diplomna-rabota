import { IconPhone, IconReturn, IconTruck } from '../icons';

/**
 * Служебната лента. На десктоп трите съобщения стоят едно до друго; под 860px
 * се сменят на всеки 4 секунди, за да не отпадне нито едно. Прагът за
 * безплатна доставка е временно в кода — става настройка в Етап 11.
 */
export function TopStrip() {
  return (
    <div className="topstrip">
      <div className="topbar wrap">
        <span className="msg msg--1">
          <IconTruck />
          Безплатна доставка над <strong>50&nbsp;€</strong>
        </span>
        <span className="sep" aria-hidden="true">·</span>
        <span className="msg msg--2">
          <IconReturn />
          Връщане до <strong>14 дни</strong>
        </span>
        <span className="sep" aria-hidden="true">·</span>
        <span className="msg msg--3">
          <IconPhone />
          Обадете се за <strong>консултация</strong>
        </span>
      </div>
    </div>
  );
}