import { zodResolver } from "@hookform/resolvers/zod";
import { useForm } from "react-hook-form";
import { Link, Navigate, useNavigate } from "react-router-dom";
import { z } from "zod";
import { useAuth } from "./auth";

const schema = z.object({
    userName: z.string().min(1, "Username is required"),
    password: z.string().min(1, "Password is required"),
});
type FormValues = z.infer<typeof schema>;

export function LoginPage() {
    const navigate = useNavigate();
    const { login, error, user } = useAuth();
    const {
        register,
        handleSubmit,
        formState: { errors, isSubmitting },
    } = useForm<FormValues>({ resolver: zodResolver(schema) });
    // A reload of /login with a live session cookie goes straight back into the app.
    if (user) return <Navigate to="/" replace />;
    return (
        <main className="auth-page">
            <form
                className="auth-card auth-form"
                onSubmit={handleSubmit(async (values) => {
                    await login(values.userName, values.password);
                    navigate("/", { replace: true });
                })}
            >
                <div className="brand">
                    <span className="brand-mark">S</span>
                    <span>Shopcart</span>
                </div>
                <h1>Sign in</h1>
                <p className="page-sub">Access the order operations workspace.</p>
                {error && (
                    <div className="error-banner">
                        {error.problem.detail ?? error.problem.title ?? "Sign in failed."}
                    </div>
                )}
                <label className="field">
                    <span>Username</span>
                    <input
                        className="text-input"
                        {...register("userName")}
                        autoComplete="username"
                    />
                    {errors.userName && (
                        <small className="field-error">{errors.userName.message}</small>
                    )}
                </label>
                <label className="field">
                    <span>Password</span>
                    <input
                        className="text-input"
                        type="password"
                        {...register("password")}
                        autoComplete="current-password"
                    />
                    {errors.password && (
                        <small className="field-error">{errors.password.message}</small>
                    )}
                </label>
                <button className="btn btn-primary auth-submit" disabled={isSubmitting}>
                    {isSubmitting ? "Signing in…" : "Sign in"}
                </button>
                <p className="auth-footnote">
                    Need an account? <Link to="/register">Register</Link>
                </p>
                <p className="auth-demo">
                    Development users: customer <strong>demo</strong> / <strong>Demo1234</strong>,
                    customer <strong>jane</strong> / <strong>Jane1234</strong>, admin{" "}
                    <strong>admin</strong> / <strong>Admin1234</strong>
                </p>
            </form>
        </main>
    );
}
