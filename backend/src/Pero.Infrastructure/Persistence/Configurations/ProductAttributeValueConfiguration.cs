using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Configurations;

public class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> builder)
    {
        // Точно едната от двете колони е попълнена (Р43). Проверката е в
        // базата, не само в услугата: ред с двете празни е спецификация без
        // стойност, а ред с двете попълнени е спецификация с две стойности —
        // и двете са безсмислени, и двете биха се показали на страницата.
        builder.ToTable("ProductAttributeValues", tablica => tablica.HasCheckConstraint(
            "CK_ProductAttributeValues_EdnaStoynost",
            "([AttributeValueId] IS NOT NULL AND [RawValue] IS NULL)" +
            " OR ([AttributeValueId] IS NULL AND [RawValue] IS NOT NULL)"));

        builder.HasKey(svoystvo => svoystvo.Id);

        builder.Property(svoystvo => svoystvo.RawValue).HasMaxLength(400);

        // Един продукт носи един атрибут най-много веднъж. „Материал: месинг“
        // и „Материал: лак“ на един продукт са множествен избор — той минава
        // през няколко реда със РАЗЛИЧНИ стойности, но не през два реда с
        // един и същ атрибут и една и съща стойност.
        builder.HasIndex(svoystvo => new
        {
            svoystvo.ProductId,
            svoystvo.AttributeId,
            svoystvo.AttributeValueId,
        }).IsUnique();

        // Фасетите броят по стойност: „колко продукта носят черно“, по едно
        // броене на филтърен тип (Р61). Индексът е изписан, за да се ВИЖДА
        // защо го има, но той съществува от M0007: EF го прави сам за всеки
        // чужд ключ и затова M0009 не добави нищо тук. Планът на Етап 7 го
        // искаше като нов индекс — не е нужен.
        builder.HasIndex(svoystvo => svoystvo.AttributeValueId);

        // Акцентите се четат за ЕДИН продукт, винаги филтрирани (Р80).
        // Филтрираният индекс пази само отметнатите редове: те са 2–6 на
        // продукт, а таблицата расте с десетки на продукт.
        builder.HasIndex(svoystvo => new { svoystvo.ProductId, svoystvo.IsHighlight })
            .HasFilter("[IsHighlight] = 1");

        builder.HasOne(svoystvo => svoystvo.Product)
            .WithMany()
            .HasForeignKey(svoystvo => svoystvo.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // `Restrict`: Р34 на ниво база. Атрибут, който се ползва в
        // спецификация, не се трие — спецификацията би останала без етикет.
        builder.HasOne(svoystvo => svoystvo.Attribute)
            .WithMany()
            .HasForeignKey(svoystvo => svoystvo.AttributeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(svoystvo => svoystvo.AttributeValue)
            .WithMany()
            .HasForeignKey(svoystvo => svoystvo.AttributeValueId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
