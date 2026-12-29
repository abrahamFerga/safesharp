#![allow(unused, non_snake_case)]
struct Table { items: Box<[i32]> }
impl Table { fn rest(&self) -> &[i32] { &self.items[1..] } }
fn run() -> i32 {
    let table = Table { items: Box::new([1, 2]) };
    table.rest().len() as i32
}
fn main() { std::process::exit(run()); }
