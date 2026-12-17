#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Make(1);
    let first = Take(a);
    a = Box::default();
    a.Value = a.Value + 32;
    return first + Take(a);
}
fn main() { std::process::exit(Run()); }
