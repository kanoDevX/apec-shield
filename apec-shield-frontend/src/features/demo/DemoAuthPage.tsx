/** AuthShell preview for prompt 01 (the real sign-in arrives in prompt 02). Developer page. */
import { AuthShell } from "@/components/layout/AuthShell";
import { Button } from "@/components/ui/Button";
import { Input } from "@/components/ui/Input";

export function DemoAuthPage() {
  return (
    <AuthShell
      brandTitle="Fair exams for APEC PetroTechnic"
      brandText="Tests, live monitoring and results for teachers and students of the college."
    >
      <form className="card flex flex-col gap-5 p-8" onSubmit={(e) => e.preventDefault()}>
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-bold tracking-tight">Sign in</h1>
          <p className="text-sm text-muted">Use the login your college gave you.</p>
        </div>
        <Input label="Login" autoComplete="username" />
        <Input label="Password" type="password" autoComplete="current-password" />
        <Button type="submit" size="lg">
          Sign in
        </Button>
      </form>
    </AuthShell>
  );
}
