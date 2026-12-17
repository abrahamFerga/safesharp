#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Box::default();
    a.Value = 41;
    let mut b = a;
    let mut c = b;
    c.Value = c.Value + 1;
    return c.Value;
}
fn main() { std::process::exit(Run()); }
