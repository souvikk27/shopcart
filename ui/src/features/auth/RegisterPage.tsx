import { zodResolver } from "@hookform/resolvers/zod";
import { useForm } from "react-hook-form";
import { Link, useNavigate } from "react-router-dom";
import { z } from "zod";
import { useAuth } from "./auth";

const schema = z.object({
    userName: z.string().min(3),
    email: z.string().email(),
    password: z.string().min(8),
    tenantId: z.string().min(1),
});
type FormValues = z.infer<typeof schema>;

export function RegisterPage() {
    const navigate = useNavigate();
    const { register: registerUser, error } = useAuth();
    const {
        register,
        handleSubmit,
        formState: { errors, isSubmitting },
    } = useForm<FormValues>({
        resolver: zodResolver(schema),
        defaultValues: { tenantId: "demo-tenant" },
    });
    return (
        <main className="auth-page">
            <form
                className="auth-card auth-form"
                onSubmit={handleSubmit(async (values) => {
                    await registerUser(
                        values.userName,
                        values.email,
                        values.password,
                        values.tenantId,
                    );
                    navigate("/", { replace: true });
                })}
            >
                <div className="brand">
                    <span className="brand-mark">S</span>
                    <span>Shopcart</span>
                </div>
                <h1>Create account</h1>
                <p className="page-sub">Create an Identity account for this workspace.</p>
                {error && (
                    <div className="error-banner">
                        {error.problem.detail ?? error.problem.title ?? "Registration failed."}
                    </div>
                )}
                <label className="field">
                    <span>Username</span>
                    <input className="text-input" {...register("userName")} />
                    {errors.userName && (
                        <small className="field-error">{errors.userName.message}</small>
                    )}
                </label>
                <label className="field">
                    <span>Email</span>
                    <input className="text-input" type="email" {...register("email")} />
                    {errors.email && <small className="field-error">{errors.email.message}</small>}
                </label>
                <label className="field">
                    <span>Password</span>
                    <input className="text-input" type="password" {...register("password")} />
                    {errors.password && (
                        <small className="field-error">{errors.password.message}</small>
                    )}
                </label>
                <label className="field">
                    <span>Tenant</span>
                    <input className="text-input" {...register("tenantId")} />
                    {errors.tenantId && (
                        <small className="field-error">{errors.tenantId.message}</small>
                    )}
                </label>
                <button className="btn btn-primary auth-submit" disabled={isSubmitting}>
                    {isSubmitting ? "Creating…" : "Create account"}
                </button>
                <p className="auth-footnote">
                    Already registered? <Link to="/login">Sign in</Link>
                </p>
            </form>
        </main>
    );
}
