import { usePredlozheniya } from '../../api/kolichka';
import { ProduktovaKarta } from '../katalog/ProduktovaKarta';

/**
 * „Допълни поръчката“ (Р213): какво върви с нещата в количката.
 *
 * Без нито една карта не рисува нищо, и докато зарежда, и при грешка: предложението не
 * бива да пречи на поръчката.
 */
export function DopalniPorachkata({ produkti }: { produkti: string[] }) {
  const { data } = usePredlozheniya(produkti);

  if (data === undefined || data.length === 0) {
    return null;
  }

  return (
    <section className="dopalni" aria-labelledby="dopalni-porachkata">
      <h2 id="dopalni-porachkata">Допълни поръчката</h2>
      <div className="grid">
        {data.map((karta) => (
          <ProduktovaKarta key={karta.id} karta={karta} />
        ))}
      </div>
    </section>
  );
}
