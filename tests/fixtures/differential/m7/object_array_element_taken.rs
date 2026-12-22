#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Take(slot: &mut Option<Box<Item>>) -> Option<Box<Item>> { slot.take() }
fn Count(a: &Box<[Option<Box<Item>>]>) -> i32 {
    let mut n = 0;
    for element in a.iter() {
        if element.is_some() {
            n += 1;
        }
    }
    n
}
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), item(2), item(3)]);
    let mut b = array(3);
    b[2] = Take(&mut a[0]);
    let mut c = Take(&mut a[2]);
    c.as_mut().unwrap().Value = 30;
    b[0] = c;
    let result = Count(&a) * 100 + b[0].as_ref().unwrap().Value + b[2].as_ref().unwrap().Value;
    println!("{}", result);
    return result % 100;
}
fn main() { std::process::exit(Run()); }
