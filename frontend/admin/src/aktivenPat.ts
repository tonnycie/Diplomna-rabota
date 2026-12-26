/**
 * Кой запис от менюто е избран на този адрес: най-дългият, който съвпада по
 * цели сегменти, или `null` (Р171).
 *
 * `NavLink` решава за всеки запис поотделно и затова не стига: без `end` на
 * `/produkti/nov` светят и „Всички продукти“, и „Добави нов продукт“, а с
 * `end` при редакция на продукт (`/produkti/<ид>`) не свети нищо.
 *
 * Наклонената черта след двата адреса прави сравнението по сегменти: без нея
 * `/produktite` би съвпаднало с `/produkti`.
 *
 * Без нито един import, за да се проверява самостоятелно.
 */
export function aktivenPat(pathname: string, patishta: readonly string[]): string | null {
  let nayDalag: string | null = null;

  for (const pat of patishta) {
    if (`${pathname}/`.startsWith(`${pat}/`) && pat.length > (nayDalag?.length ?? 0)) {
      nayDalag = pat;
    }
  }

  return nayDalag;
}
