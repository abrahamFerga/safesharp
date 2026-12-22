#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }
fn Run() -> i32 {
    let mut a = array(3);
    for i in 0..a.len() {
        a[i] = item(i as i32);
    }
    for i in 0..a.len() {
        a[i].as_mut().unwrap().Value += 10;
    }
    let middle = &mut a[1];
    middle.as_mut().unwrap().Value *= 2;
    for element in a.iter_mut() {
        element.as_mut().unwrap().Value += 1;
    }
    return a[0].as_ref().unwrap().Value + a[1].as_ref().unwrap().Value + a[2].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
