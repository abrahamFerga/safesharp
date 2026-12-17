#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let a = Make(3);
    let c = a.Value > 5 && Take(a) == 3;
    if c { return 1; }
    return a.Value;
}
fn main() { std::process::exit(Run()); }
