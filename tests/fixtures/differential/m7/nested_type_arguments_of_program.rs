struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Swap<T>(a: &mut Option<T>, b: &mut Option<T>) { std::mem::swap(a, b); }
fn Choose<T>(first: bool, a: T, b: T) -> T { if first { return a; } return b; }
struct Holder<T> { value: T }
fn main() {
    let mut holder = Box::new(Holder { value: vec![1] });
    holder.value.push(2);
    print!("{}\r\n", holder.value.len());
    holder.value = vec![4, 5, 6];
    print!("{}\r\n", holder.value[2]);
    let mut holders: Vec<Box<Holder<Box<[i32]>>>> = vec![Box::new(Holder { value: Box::new([0; 3]) })];
    holders[0].value[1] = 8;
    print!("{}\r\n", holders[0].value[1]);
    let mut few = Some(vec![item(1)]);
    let mut many = Some(vec![item(2), item(3), item(4)]);
    Swap(&mut few, &mut many);
    print!("{}\r\n", few.as_ref().unwrap().len());
    let chosen = Choose(false, few, many);
    print!("{}\r\n", chosen.unwrap()[0].Value);
    let mut a: Option<Box<[i32]>> = Some(Box::new([1, 2]));
    let mut b: Option<Box<[i32]>> = None;
    Swap(&mut a, &mut b);
    print!("{}\r\n", if a.is_none() { 1 } else { 0 });
    let b = b.unwrap();
    std::process::exit(Choose(true, b.len() as i32, 5) * 10 + b[1]);
}
