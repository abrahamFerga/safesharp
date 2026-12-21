#![allow(unused, non_snake_case)]
type Array = std::boxed::Box<[i32]>;
fn New(length: usize) -> Array { vec![0; length].into_boxed_slice() }
fn Fill(items: &mut Array, start: i32) { for i in 0..items.len() { items[i] = start + i as i32; } }
fn Sum(items: &Array) -> i32 { let mut sum = 0; for item in items.iter() { sum += *item; } sum }
fn Grow(items: &mut Array) {
    let mut larger = New(items.len() * 2);
    for i in 0..items.len() { larger[i] = items[i]; }
    *items = larger;
}
fn main() {
    let mut items = New(3);
    Fill(&mut items, 5);
    Grow(&mut items);
    let last = items.len() - 1;
    items[last] = 7;
    let result = Sum(&items) * 10 + items.len() as i32;
    println!("{}", result);
    std::process::exit(result % 100);
}
