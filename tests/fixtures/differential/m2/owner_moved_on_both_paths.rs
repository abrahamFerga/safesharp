#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Make(4);
    let r;
    if a.Value > 3 { r = Take(a); } else { let b = a; r = b.Value - 1; }
    a = Make(5);
    return r + a.Value;
}
fn main() { std::process::exit(Run()); }
