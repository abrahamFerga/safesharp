#![allow(unused, non_snake_case)]
struct Item;
fn run() -> i32 {
    let items: Box<[Option<Box<Item>>]> = Box::new([Some(Box::new(Item))]);
    let span = &items[..];
    span.len() as i32 - 1
}
fn main() { std::process::exit(run()); }
