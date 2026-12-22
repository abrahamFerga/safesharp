#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Take(slot: &mut Option<Box<Item>>) -> Option<Box<Item>> { slot.take() }
fn Exchange(a: &mut Box<[Option<Box<Item>>]>, i: i32, j: i32) {
    let t = Take(&mut a[i as usize]);
    a[i as usize] = Take(&mut a[j as usize]);
    a[j as usize] = t;
}
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2), item(3)]);
    Exchange(&mut a, 0, 2);
    let result = a[0].as_ref().unwrap().Value * 50 + a[1].as_ref().unwrap().Value * 10 + a[2].as_ref().unwrap().Value;
    println!("{}", result);
    return result % 100;
}
fn main() { std::process::exit(Run()); }
