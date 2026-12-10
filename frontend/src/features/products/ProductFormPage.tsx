import { zodResolver } from "@hookform/resolvers/zod";
import { useEffect, useState, type ReactNode } from "react";
import { useForm } from "react-hook-form";
import { Link, useNavigate, useParams } from "react-router-dom";
import { z } from "zod";
import type { Category, Supplier } from "../../services/types";
import { problemMessage } from "../../shared/format";
import { productService } from "./productService";

const schema = z.object({
  productName: z.string().trim().min(2, "El nombre debe tener al menos 2 caracteres.").max(200),
  supplierId: z.string().uuid("Selecciona un proveedor."),
  categoryId: z.string().uuid("Selecciona una categoría."),
  quantityPerUnit: z.string().trim().min(1, "Indica la cantidad por unidad.").max(100),
  unitPrice: z.number({ invalid_type_error: "El precio es obligatorio." }).min(0, "El precio no puede ser negativo."),
  unitsInStock: z.number({ invalid_type_error: "El stock es obligatorio." }).int().min(0, "El stock no puede ser negativo."),
  unitsOnOrder: z.number({ invalid_type_error: "Las unidades pedidas son obligatorias." }).int().min(0),
  reorderLevel: z.number({ invalid_type_error: "El punto de reorden es obligatorio." }).int().min(0),
  discontinued: z.boolean()
});

type FormValues = z.infer<typeof schema>;

const emptyValues: FormValues = {
  productName: "", supplierId: "", categoryId: "", quantityPerUnit: "1 unidad",
  unitPrice: 0, unitsInStock: 0, unitsOnOrder: 0, reorderLevel: 0, discontinued: false
};

function Field({ label, message, children }: { label: string; message?: string; children: ReactNode }) {
  return <label><span>{label}</span>{children}{message ? <small>{message}</small> : null}</label>;
}

export function ProductFormPage({ mode = "create" }: { mode?: "create" | "edit" }) {
  const { id } = useParams();
  const editing = mode === "edit" && Boolean(id);
  const navigate = useNavigate();
  const [categories, setCategories] = useState<Category[]>([]);
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const { register, handleSubmit, reset, formState: { errors, isSubmitting } } = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: emptyValues });

  useEffect(() => {
    Promise.all([productService.categories(), productService.suppliers()])
      .then(([nextCategories, nextSuppliers]) => { setCategories(nextCategories); setSuppliers(nextSuppliers); })
      .catch((error: unknown) => setError(problemMessage(error)));
  }, []);

  useEffect(() => {
    if (!editing || !id) {
      reset(emptyValues);
      return;
    }
    productService.detail(id).then(({ productName, supplierId, categoryId, quantityPerUnit, unitPrice, unitsInStock, unitsOnOrder, reorderLevel, discontinued }) => {
      reset({ productName, supplierId, categoryId, quantityPerUnit, unitPrice, unitsInStock, unitsOnOrder, reorderLevel, discontinued });
    }).catch((error: unknown) => setError(problemMessage(error)));
  }, [editing, id, reset]);

  async function onSubmit(values: FormValues) {
    setError("");
    setMessage("");
    try {
      if (editing && id) {
        await productService.update(id, values);
        setMessage("Producto actualizado.");
        await navigate(`/productos/${id}`);
        return;
      }
      const created = await productService.create(values);
      setMessage("Producto creado.");
      await navigate(`/productos/${created.productId}`);
    } catch (error: unknown) {
      setError(problemMessage(error));
    }
  }

  return (
    <section className="center-sheet">
      <p className="eyebrow">{editing ? "Edición" : "Alta"}</p>
      <h2>{editing ? "Editar producto" : "Nuevo producto"}</h2>
      <form className="card form-grid" onSubmit={handleSubmit(onSubmit)}>
        <Field label="Nombre" message={errors.productName?.message}><input {...register("productName")} /></Field>
        <Field label="Cantidad por unidad" message={errors.quantityPerUnit?.message}><input {...register("quantityPerUnit")} /></Field>
        <Field label="Categoría" message={errors.categoryId?.message}><select {...register("categoryId")}><option value="">Selecciona</option>{categories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}</select></Field>
        <Field label="Proveedor" message={errors.supplierId?.message}><select {...register("supplierId")}><option value="">Selecciona</option>{suppliers.map((supplier) => <option key={supplier.id} value={supplier.id}>{supplier.companyName}</option>)}</select></Field>
        <Field label="Precio" message={errors.unitPrice?.message}><input type="number" step="0.01" {...register("unitPrice", { valueAsNumber: true })} /></Field>
        <Field label="Stock" message={errors.unitsInStock?.message}><input type="number" {...register("unitsInStock", { valueAsNumber: true })} /></Field>
        <Field label="Unidades pedidas" message={errors.unitsOnOrder?.message}><input type="number" {...register("unitsOnOrder", { valueAsNumber: true })} /></Field>
        <Field label="Punto de reorden" message={errors.reorderLevel?.message}><input type="number" {...register("reorderLevel", { valueAsNumber: true })} /></Field>
        <label className="check"><input type="checkbox" {...register("discontinued")} /><span>Descontinuado</span></label>
        {error ? <p className="error">{error}</p> : null}
        {message ? <p className="ok">{message}</p> : null}
        <div className="row-actions"><Link className="button ghost" to="/productos">Volver al listado</Link><button type="submit" disabled={isSubmitting}>{isSubmitting ? "Guardando..." : "Guardar"}</button></div>
      </form>
    </section>
  );
}
