interface MobilnaLentaProps {
  broyFiltri: number;
  obshto: number;
  podredba: string;
  onFiltri: () => void;
}

/**
 * Залепената лента на мобилно (секция „рамка“ от проучването, О5).
 *
 * Под 860 px филтрите не могат да стоят в странична колона — там е цялата
 * ширина на екрана. Затова панелът става чекмедже, а входът към него е
 * залепен долу: Baymard мери, че филтър, до който се стига само след скрол
 * до горе, не се ползва.
 *
 * Броят приложени филтри стои на бутона, защото е единственото, което казва
 * „списъкът е стеснен“, когато чиповете са извън екрана.
 */
export function MobilnaLenta({
  broyFiltri,
  obshto,
  podredba,
  onFiltri,
}: MobilnaLentaProps) {
  return (
    <div className="mlenta">
      <button type="button" className="mlenta__btn" onClick={onFiltri}>
        Филтри
        {broyFiltri > 0 && <span className="mlenta__broy">{broyFiltri}</span>}
      </button>

      {/* Подредбата води до самото падащо меню горе: второ меню тук би било
          втори източник на истината за една и съща стойност. */}
      <a className="mlenta__btn mlenta__btn--tiha" href="#podredba">
        Подреди: <span>{podredba}</span>
      </a>

      <span className="mlenta__obshto">{obshto}</span>
    </div>
  );
}
