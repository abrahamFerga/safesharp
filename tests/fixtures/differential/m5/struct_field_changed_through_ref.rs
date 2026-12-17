#![allow(unused, non_snake_case)]
#[derive(Default, Clone, Copy)]
struct Pair { A: i32, B: i32, Flag: bool }
fn Make(a: i32, b: i32) -> Pair { let mut p = Pair::default(); p.A = a; p.B = b; p }
fn Swap(mut p: Pair) -> Pair { let t = p.A; p.A = p.B; p.B = t; p }
fn Total(p: Pair) -> i32 { if p.Flag { return p.A + p.B + 100; } p.A + p.B }
fn AddTo(target: &mut i32, amount: i32) -> i32 { *target = *target + amount; *target }
fn Sum(a: &i32, b: &i32) -> i32 { *a * 10 + *b }
fn Mix(target: &mut i32, p: Pair) -> i32 { *target = *target + p.B; *target }
/// Keeps a loan until the end of the scope, as C# scopes do in SafeSharp.
fn Hold<T>(reference: T) { }
fn Run() -> i32 {
    let mut p = Make(1, 2);
    let mut q = p;
    {
        let r = &mut p.B;
        *r = *r * 3;
        let f = &mut q.Flag;
        *f = true;
        Hold(r);
        Hold(f);
    }
    if p.Flag { return 1; }
    if !q.Flag { return 2; }
    return p.B * 10 + q.A + q.B + 3;
}
fn main() { std::process::exit(Run()); }
