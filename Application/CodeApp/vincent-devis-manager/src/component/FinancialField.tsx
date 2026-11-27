
type FinancialFieldProps = {
  label: string;
  value?: number;
  suffix?: string;
};

export function FinancialField({
  label,
  value,
  suffix = ""
}: FinancialFieldProps) {
  const formatted =
    value == null
      ? "—"
      : new Intl.NumberFormat("fr-FR", {
          maximumFractionDigits: 2
        }).format(value) + (suffix ? ` ${suffix}` : "");

  return (
    <div className="financial-field">
      <span>{label}</span>
      <strong>{formatted}</strong>
    </div>
  );
}
