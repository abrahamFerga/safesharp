#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let a = Make(5);
    let b = Make(1);
    let skipped = b.Value == 2 && Take(b) == 1;
    if skipped || a.Value != 5 { return 1; }
    return Take(a);
}
fn main() { std::process::exit(Run()); }
