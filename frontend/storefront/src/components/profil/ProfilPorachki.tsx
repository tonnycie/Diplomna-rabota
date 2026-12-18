import type { Adres } from '../../adres';
import { Vrazka } from '../../navigaciya';

/**
 * Моите поръчки (Етап 9, Р90).
 *
 * Екранът влиза сега, с честно празно състояние: връзка в менюто, която води на
 * `#`, е по-лоша от екран, който казва „още нямате поръчки“ и води към
 * каталога. Поръчките идват в Етап 13 и този екран ще ги покаже, без да се
 * мести нищо друго.
 *
 * Крайната точка `/api/account/orders` СЪЩЕСТВУВА и връща празен списък —
 * затова екранът не казва „скоро“, а точно каквото ще казва и утре на клиент
 * без поръчки.
 */
export function ProfilPorachki({ adres }: { adres: Adres }) {
  return (
    <section className="pf-blok" aria-labelledby="pf-porachki-h">
      <h2 id="pf-porachki-h">Моите поръчки</h2>

      <div className="pf-prazna-zona">
        <p>Още нямаш поръчки.</p>
        <p className="pf-pomosht">
          Щом направиш първата, тук ще виждаш какво си поръчал, докъде е стигнало
          и кога да го очакваш.
        </p>

        <Vrazka adres={adres} kam="/" className="pf-glaven">
          Разгледай каталога
        </Vrazka>
      </div>
    </section>
  );
}
