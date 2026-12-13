import { zodResolver } from "@hookform/resolvers/zod";
import { useEffect, useState, type ReactNode } from "react";
import { useForm } from "react-hook-form";
import { Link, useNavigate, useParams } from "react-router-dom";
import { z } from "zod";
import type { Category, Supplier } from "../../services/types";
import { Breadcrumb } from "../../shared/Breadcrumb";
import { isCancelled, problemMessage, statusOf } from "../../shared/format";
import { productService } from "./productService";

// Mismas reglas que valida la API, para avisar antes de enviar.
const schema = z.object({
  productName: z
    .string()
    .trim()
    .min(2, "El nombre debe tener al menos 2 caracteres.")
    .max(200, "El nombre admite hasta 200 caracteres."),
  supplierId: z.guid("Selecciona un proveedor."),
  categoryId: z.guid("Selecciona una categoría."),
  quantityPerUnit: z
    .string()
    .trim()
    .min(1, "Indica la cantidad por unidad.")
    .max(100, "La cantidad por unidad admite hasta 100 caracteres.")
    .refine((value) => !value.startsWith("-"), "La cantidad por unidad no puede ser negativa."),
  unitPrice: z.number("El precio es obligatorio.").min(0, "El precio no puede ser negativo."),
  unitsInStock: z
    .number("El stock es obligatorio.")
    .int("El stock debe ser un número entero.")
    .min(0, "El stock no puede ser negativo."),
  unitsOnOrder: z
    .number("Las unidades pedidas son obligatorias.")
    .int("Las unidades pedidas deben ser un número entero.")
    .min(0, "Las unidades pedidas no pueden ser negativas."),
  reorderLevel: z
    .number("El punto de reorden es obligatorio.")
    .int("El punto de reorden debe ser un número entero.")
    .min(0, "El punto de reorden no puede ser negativo."),
  discontinued: z.boolean()
});

type FormValues = z.infer<typeof schema>;

const emptyValues: FormValues = {
  productName: "",
  supplierId: "",
  categoryId: "",
  quantityPerUnit: "1 unidad",
  unitPrice: 0,
  unitsInStock: 0,
  unitsOnOrder: 0,
  reorderLevel: 0,
  discontinued: false
};

function Field({ label, message, children }: Readonly<{ label: string; message?: string; children: ReactNode }>) {
  return (
    <div>
      <label>
        <span>{label}</span>
        {children}
      </label>
      {message ? <small role="alert">{message}</small> : null}
    </div>
  );
}

function Choices<T extends { id: string }>({ items, label }: Readonly<{ items: T[]; label: (item: T) => string }>) {
  return (
    <>
      <option value="">Selecciona</option>
      {items.map((item) => (
        <option key={item.id} value={item.id}>
          {label(item)}
        </option>
      ))}
    </>
  );
}

export function ProductCreatePage() {
  return <ProductForm />;
}

export function ProductEditPage() {
  const { id } = useParams();
  return <ProductForm productId={id} />;
}

function ProductForm({ productId }: Readonly<{ productId?: string }>) {
  const editing = productId !== undefined;
  const navigate = useNavigate();
  const [categories, setCategories] = useState<Category[]>([]);
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);
  const [listsReady, setListsReady] = useState(false);
  const [loaded, setLoaded] = useState<FormValues | null>(null);
  const [etag, setEtag] = useState("");
  const [error, setError] = useState("");
  const [conflict, setConflict] = useState(false);
  const [loadKey, setLoadKey] = useState(0);
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting }
  } = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: emptyValues, mode: "onChange" });
  const report = (reason: unknown) => {
    if (!isCancelled(reason)) setError(problemMessage(reason));
  };

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([productService.categories(controller.signal), productService.suppliers(controller.signal)])
      .then(([nextCategories, nextSuppliers]) => {
        setCategories(nextCategories);
        setSuppliers(nextSuppliers);
        setListsReady(true);
      })
      .catch(report);
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!productId) return;
    const controller = new AbortController();
    productService
      .detail(productId, controller.signal)
      .then(({ product, etag: loadedEtag }) => {
        setEtag(loadedEtag);
        setConflict(false);
        setError("");
        setLoaded({
          productName: product.productName,
          supplierId: product.supplierId,
          categoryId: product.categoryId,
          quantityPerUnit: product.quantityPerUnit,
          unitPrice: product.unitPrice,
          unitsInStock: product.unitsInStock,
          unitsOnOrder: product.unitsOnOrder,
          reorderLevel: product.reorderLevel,
          discontinued: product.discontinued
        });
      })
      .catch(report);
    return () => controller.abort();
  }, [productId, loadKey]);

  // Los valores se aplican cuando las listas ya están en pantalla: un <select> no puede marcar
  // una opción que todavía no existe.
  useEffect(() => {
    if (loaded && listsReady) reset(loaded);
  }, [loaded, listsReady, reset]);

  async function onSubmit(values: FormValues) {
    setError("");
    try {
      // Al editar se envía la versión leída: si otra persona guardó antes, la API responde 412.
      const saved = productId
        ? await productService.update(productId, values, etag)
        : await productService.create(values);
      await navigate(`/productos/${saved.productId}`);
    } catch (reason: unknown) {
      setConflict(statusOf(reason) === 412);
      setError(problemMessage(reason));
    }
  }

  return (
    <section className="center-sheet">
      <Breadcrumb
        items={[
          { label: "Inventario" },
          { label: "Productos", to: "/productos" },
          { label: editing ? "Editar producto" : "Nuevo producto" }
        ]}
      />
      <h2>{editing ? "Editar producto" : "Nuevo producto"}</h2>
      <form className="card form-grid" onSubmit={handleSubmit(onSubmit)} noValidate>
        <h3 className="form-section">Información general</h3>
        <Field label="Nombre" message={errors.productName?.message}>
          <input {...register("productName")} />
        </Field>
        <Field label="Cantidad por unidad" message={errors.quantityPerUnit?.message}>
          <input {...register("quantityPerUnit")} />
        </Field>
        <Field label="Categoría" message={errors.categoryId?.message}>
          <select {...register("categoryId")}>
            <Choices items={categories} label={(category) => category.name} />
          </select>
        </Field>
        <Field label="Proveedor" message={errors.supplierId?.message}>
          <select {...register("supplierId")}>
            <Choices items={suppliers} label={(supplier) => supplier.companyName} />
          </select>
        </Field>
        <h3 className="form-section">Inventario y precios</h3>
        <Field label="Precio" message={errors.unitPrice?.message}>
          <span className="money-field">
            <input type="number" step="0.01" {...register("unitPrice", { valueAsNumber: true })} />
          </span>
        </Field>
        <Field label="Stock" message={errors.unitsInStock?.message}>
          <input type="number" step={1} {...register("unitsInStock", { valueAsNumber: true })} />
        </Field>
        <Field label="Unidades pedidas" message={errors.unitsOnOrder?.message}>
          <input type="number" step={1} {...register("unitsOnOrder", { valueAsNumber: true })} />
        </Field>
        <Field label="Punto de reorden" message={errors.reorderLevel?.message}>
          <input type="number" step={1} {...register("reorderLevel", { valueAsNumber: true })} />
        </Field>
        <label className="check">
          <input type="checkbox" {...register("discontinued")} />
          <span>Descontinuado</span>
        </label>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        <div className="row-actions">
          <Link className="button ghost" to="/productos">
            Volver al listado
          </Link>
          {conflict ? (
            <button type="button" className="ghost" onClick={() => setLoadKey((value) => value + 1)}>
              Recargar
            </button>
          ) : null}
          <button type="submit" disabled={isSubmitting}>
            {isSubmitting ? "Guardando..." : "Guardar"}
          </button>
        </div>
      </form>
    </section>
  );
}
